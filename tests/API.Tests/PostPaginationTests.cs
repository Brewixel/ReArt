using Application.Core;
using Application.Interfaces;
using Application.Posts;
using Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Persistence;

namespace API.Tests;

public class PostPaginationTests
{
	[Fact]
	public async Task TraversesPostsWithTiedDatesAndStopsAtTheLastPage()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		await using var context = new DataContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
		await context.Database.EnsureCreatedAsync();
		var handler = CreateHandler(context);
		var emptyPage = await LoadPage(handler);
		Assert.Empty(emptyPage.Items);
		Assert.Null(emptyPage.NextCursor);
		Assert.False(emptyPage.HasNextPage);

		var date = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(1234);
		Guid[] ids = [
			Guid.Parse("e0000000-0000-0000-0000-000000000000"),
			Guid.Parse("a0000000-0000-0000-0000-000000000000"),
			Guid.Parse("09000000-0000-0000-0000-000000000000"),
			Guid.Parse("f0000000-0000-0000-0000-000000000000"),
			Guid.Parse("10000000-0000-0000-0000-000000000000")
		];
		var author = new AppUser { UserName = "author", DisplayName = "Author" };
		context.Posts.AddRange(ids.Select((id, index) => new Post
		{
			Id = id, Body = "Post", CreatedAt = index < 3 ? date : date.AddTicks(-1), User = author
		}));
		await context.SaveChangesAsync();

		var first = await LoadPage(handler);
		Assert.Equal(ids[..2], first.Items.Select(post => post.Id));
		Assert.True(first.HasNextPage);
		Assert.NotNull(first.NextCursor);

		var second = await LoadPage(handler, first.NextCursor);
		Assert.Equal(ids[2..4], second.Items.Select(post => post.Id));
		Assert.True(second.HasNextPage);
		Assert.NotNull(second.NextCursor);

		var last = await LoadPage(handler, second.NextCursor);
		Assert.Equal(ids[4], Assert.Single(last.Items).Id);
		Assert.False(last.HasNextPage);
		Assert.Null(last.NextCursor);

		var exactPage = await LoadPage(handler, pageSize: ids.Length);
		Assert.Equal(ids, exactPage.Items.Select(post => post.Id));
		Assert.False(exactPage.HasNextPage);
		Assert.Null(exactPage.NextCursor);
	}

	[Fact]
	public async Task ProjectsFeedWithLikeCountsAndViewerStateInOneQuery()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var commands = new List<string>();
		await using var context = new DataContext(new DbContextOptionsBuilder()
			.UseSqlite(connection)
			.LogTo(commands.Add, new[] { RelationalEventId.CommandExecuted })
			.Options);
		await context.Database.EnsureCreatedAsync();

		var author = new AppUser
		{
			DisplayName = "Author",
			Email = "author@example.test",
			Bio = "Bio",
			Image = new Image { Format = "png", Base64Data = "avatar" }
		};
		var viewer = new AppUser { DisplayName = "Viewer" };
		var likedPost = new Post
		{
			Body = "Liked post",
			User = author,
			Image = new Image { Format = "jpeg", Base64Data = "photo" },
			Likes = new List<Like> { new() { User = author }, new() { User = viewer } }
		};
		var otherPost = new Post { User = author, Likes = new List<Like> { new() { User = author } } };
		var postWithoutAuthor = new Post();
		context.Posts.AddRange(likedPost, otherPost, postWithoutAuthor);
		await context.SaveChangesAsync();
		context.ChangeTracker.Clear();
		commands.Clear();

		var page = await LoadPage(CreateHandler(context, viewer.Id), pageSize: 3);

		var command = Assert.Single(commands);
		Assert.Contains("COUNT(*)", command);
		Assert.Contains("EXISTS", command);
		Assert.DoesNotContain("PasswordHash", command);

		var likedItem = Assert.Single(page.Items, item => item.Id == likedPost.Id);
		Assert.Equal(likedPost.Body, likedItem.Body);
		Assert.Equal(author.Id, likedItem.User.Id);
		Assert.Equal(author.DisplayName, likedItem.User.DisplayName);
		Assert.Equal(author.CreatedAt.ToLocalTime(), likedItem.User.CreatedAt);
		Assert.Equal(author.Email, likedItem.User.Email);
		Assert.Equal(author.Bio, likedItem.User.Bio);
		Assert.Null(likedItem.User.Image);
		Assert.Equal(likedPost.Image.Format, likedItem.Image.Format);
		Assert.Equal(likedPost.Image.Base64Data, likedItem.Image.Base64Data);
		Assert.Equal(2, likedItem.LikesInfo.Count);
		Assert.True(likedItem.LikesInfo.IsLiked);

		var otherItem = Assert.Single(page.Items, item => item.Id == otherPost.Id);
		Assert.Equal(1, otherItem.LikesInfo.Count);
		Assert.False(otherItem.LikesInfo.IsLiked);

		var itemWithoutAuthor = Assert.Single(page.Items, item => item.Id == postWithoutAuthor.Id);
		Assert.Null(itemWithoutAuthor.User);
		Assert.Null(itemWithoutAuthor.Image);
		Assert.Equal(0, itemWithoutAuthor.LikesInfo.Count);
		Assert.False(itemWithoutAuthor.LikesInfo.IsLiked);
	}

	[Theory]
	[InlineData(0, 0, null)]
	[InlineData(101, 0, null)]
	[InlineData(20, 1, null)]
	[InlineData(20, 0, "not a cursor!")]
	[InlineData(20, 0, "e30")]
	public async Task RejectsInvalidParameters(int pageSize, int sort, string cursor)
	{
		await using var context = new DataContext(new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options);
		var result = await CreateHandler(context).Handle(new List.Query
		{
			Params = new PostQueryParams { PageSize = pageSize, Sort = (PostSort)sort, Cursor = cursor }
		}, CancellationToken.None);

		Assert.False(result.IsSuccess);
	}

	private static List.Handler CreateHandler(DataContext context, string userId = null)
	{
		return new List.Handler(context, Mock.Of<IUserAccessor>(accessor => accessor.GetUserId() == userId));
	}

	private static async Task<CursorPage<PostDetailsDto>> LoadPage(List.Handler handler, string cursor = null, int pageSize = 2)
	{
		var result = await handler.Handle(new List.Query
		{
			Params = new PostQueryParams { Cursor = cursor, PageSize = pageSize }
		}, CancellationToken.None);

		Assert.True(result.IsSuccess, result.Error);
		return result.Value;
	}
}
