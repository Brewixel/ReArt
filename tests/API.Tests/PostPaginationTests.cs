using Application.Core;
using Application.Interfaces;
using Application.Posts;
using AutoMapper;
using Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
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

	private static List.Handler CreateHandler(DataContext context)
	{
		var mapper = new MapperConfiguration(config => config.AddProfile<MappingProfiles>()).CreateMapper();
		return new List.Handler(context, mapper, Mock.Of<IUserAccessor>());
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
