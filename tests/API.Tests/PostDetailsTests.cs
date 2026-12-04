using Application.Interfaces;
using Application.Posts;
using Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Persistence;

namespace API.Tests;

public class PostDetailsTests
{
	[Fact]
	public async Task ProjectsMatchingPostAndLikesInOneQuery()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var commands = new List<string>();
		await using var context = new DataContext(new DbContextOptionsBuilder()
			.UseSqlite(connection)
			.LogTo(commands.Add, new[] { RelationalEventId.CommandExecuted })
			.Options);
		await context.Database.EnsureCreatedAsync();

		var author = new AppUser { DisplayName = "Author" };
		var viewer = new AppUser { DisplayName = "Viewer" };
		var post = new Post
		{
			Body = "Requested post",
			User = author,
			Image = new Image { Format = "jpeg", Base64Data = "photo" },
			Likes = new List<Like> { new() { User = author }, new() { User = viewer } }
		};
		context.Posts.AddRange(new Post { Body = "Other post" }, post);
		await context.SaveChangesAsync();
		context.ChangeTracker.Clear();
		commands.Clear();

		var userAccessor = Mock.Of<IUserAccessor>(accessor => accessor.GetUserId() == viewer.Id);
		var handler = new Details.Handler(context, userAccessor);
		var result = await handler.Handle(new Details.Query { Id = post.Id }, CancellationToken.None);

		Assert.True(result.IsSuccess, result.Error);
		var dto = Assert.IsType<PostDetailsDto>(result.Value);
		Assert.Equal(post.Id, dto.Id);
		Assert.Equal(post.Body, dto.Body);
		Assert.Equal(author.Id, dto.User.Id);
		Assert.Equal(post.Image.Base64Data, dto.Image.Base64Data);
		Assert.Equal(2, dto.LikesInfo.Count);
		Assert.True(dto.LikesInfo.IsLiked);

		var command = Assert.Single(commands);
		Assert.Contains("COUNT(*)", command);
		Assert.Contains("EXISTS", command);
		Assert.DoesNotContain("PasswordHash", command);
		Assert.DoesNotContain("JOIN \"Likes\"", command);
	}

	[Fact]
	public async Task ReturnsSuccessWithNullWhenPostDoesNotExist()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		await using var context = new DataContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
		await context.Database.EnsureCreatedAsync();
		var handler = new Details.Handler(context, Mock.Of<IUserAccessor>());

		var result = await handler.Handle(new Details.Query { Id = Guid.NewGuid() }, CancellationToken.None);

		Assert.True(result.IsSuccess, result.Error);
		Assert.Null(result.Value);
	}
}
