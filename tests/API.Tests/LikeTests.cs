using Application.Core;
using Application.Interfaces;
using Application.Likes;
using Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Moq;
using Persistence;

namespace API.Tests;

public class LikeTests
{
	[Fact]
	public async Task ParallelCreatesAndDeletesAreIdempotent()
	{
		var databasePath = Path.Combine(Path.GetTempPath(), $"reart-likes-{Guid.NewGuid():N}.db");
		var connectionString = new SqliteConnectionStringBuilder
		{
			DataSource = databasePath,
			ForeignKeys = true,
			Pooling = false
		}.ToString();
		var options = new DbContextOptionsBuilder().UseSqlite(connectionString).Options;

		try
		{
			var viewer = new AppUser { DisplayName = "Viewer" };
			var author = new AppUser { DisplayName = "Author" };
			var post = new Post { User = author, Likes = new List<Like> { new() { User = author } } };
			await using var context = new DataContext(options);
			await context.Database.EnsureCreatedAsync();
			context.AddRange(viewer, post);
			await context.SaveChangesAsync();
			var userAccessor = Mock.Of<IUserAccessor>(accessor => accessor.GetUserId() == viewer.Id);

			var creates = await RunConcurrentlyAsync(options, db => new Create.Handler(db, userAccessor)
				.Handle(new Create.Command { PostId = post.Id }, CancellationToken.None));

			Assert.All(creates, result =>
			{
				Assert.True(result.IsSuccess, result.Error);
				Assert.Equal(2, result.Value.Count);
				Assert.True(result.Value.IsLiked);
			});
			Assert.Equal(1, await context.Likes.CountAsync(like => like.PostId == post.Id && like.UserId == viewer.Id));

			var deletes = await RunConcurrentlyAsync(options, db => new Delete.Handler(db, userAccessor)
				.Handle(new Delete.Command { PostId = post.Id }, CancellationToken.None));

			Assert.All(deletes, result =>
			{
				Assert.True(result.IsSuccess, result.Error);
				Assert.Equal(1, result.Value.Count);
				Assert.False(result.Value.IsLiked);
			});
			Assert.Equal(author.Id, await context.Likes.Where(like => like.PostId == post.Id)
				.Select(like => like.UserId).SingleAsync());
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	[Fact]
	public async Task MissingPostStillReturnsFailure()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
		await connection.OpenAsync();
		await using var context = new DataContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
		await context.Database.EnsureCreatedAsync();
		var user = new AppUser { DisplayName = "Viewer" };
		context.Users.Add(user);
		await context.SaveChangesAsync();
		var userAccessor = Mock.Of<IUserAccessor>(accessor => accessor.GetUserId() == user.Id);
		var postId = Guid.NewGuid();

		var create = await new Create.Handler(context, userAccessor)
			.Handle(new Create.Command { PostId = postId }, CancellationToken.None);
		var delete = await new Delete.Handler(context, userAccessor)
			.Handle(new Delete.Command { PostId = postId }, CancellationToken.None);

		Assert.False(create.IsSuccess);
		Assert.False(delete.IsSuccess);
		Assert.Empty(await context.Likes.ToListAsync());
	}

	[Fact]
	public async Task MigrationKeepsEarliestLikeAndEnforcesRequiredUniquePair()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
		await connection.OpenAsync();
		await using var context = new DataContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
		var migrator = context.GetService<IMigrator>();
		await migrator.MigrateAsync("20261203123924_AddPostPaginationIndex");
		var user = new AppUser { DisplayName = "Viewer" };
		var post = new Post { User = user };
		context.Posts.Add(post);
		await context.SaveChangesAsync();

		var firstLikeId = Guid.NewGuid();
		var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		await context.Database.ExecuteSqlInterpolatedAsync($"""
			INSERT INTO "Likes" ("Id", "PostId", "UserId", "CreatedAt") VALUES
			({Guid.NewGuid()}, {post.Id}, {user.Id}, {createdAt.AddDays(1)}),
			({firstLikeId}, {post.Id}, {user.Id}, {createdAt}),
			({Guid.NewGuid()}, {post.Id}, NULL, {createdAt})
			""");

		await migrator.MigrateAsync();

		Assert.Equal(firstLikeId, await context.Likes.Select(like => like.Id).SingleAsync());
		var duplicate = await Assert.ThrowsAsync<SqliteException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
			INSERT INTO "Likes" ("Id", "PostId", "UserId", "CreatedAt")
			VALUES ({Guid.NewGuid()}, {post.Id}, {user.Id}, {createdAt})
			"""));
		Assert.Equal(2067, duplicate.SqliteExtendedErrorCode);
		var missingUser = await Assert.ThrowsAsync<SqliteException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
			INSERT INTO "Likes" ("Id", "PostId", "UserId", "CreatedAt")
			VALUES ({Guid.NewGuid()}, {post.Id}, NULL, {createdAt})
			"""));
		Assert.Equal(1299, missingUser.SqliteExtendedErrorCode);
	}

	private static Task<Result<LikesInfo>[]> RunConcurrentlyAsync(
		DbContextOptions options, Func<DataContext, Task<Result<LikesInfo>>> operation)
	{
		var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var first = RunAsync();
		var second = RunAsync();
		start.SetResult();
		return Task.WhenAll(first, second);

		async Task<Result<LikesInfo>> RunAsync()
		{
			await start.Task;
			await using var context = new DataContext(options);
			return await operation(context);
		}
	}
}
