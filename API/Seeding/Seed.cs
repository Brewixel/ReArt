using Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Persistence;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace API.Seeding;

internal static class Seed
{
	private const string DemoPassword = "ReArtDemo2026!";
	private const int DemoUserCount = 100;

	public static async Task RunAsync(IServiceProvider services)
	{
		await using var scope = services.CreateAsyncScope();
		var context = scope.ServiceProvider.GetRequiredService<DataContext>();
		await context.Database.MigrateAsync();

		await using var transaction = await context.Database.BeginTransactionAsync();
		if (await context.Users.AnyAsync() || await context.Posts.AnyAsync())
			return;

		var latestPostDate = DateTime.UtcNow.AddHours(-1);
		var earliestPostDate = latestPostDate.AddDays(-7);
		var wallpapers = await LoadWallpapersAsync(earliestPostDate);
		var accountDate = earliestPostDate.AddDays(-1);
		AppUser[] authors =
		[
			CreateAuthor("alex", "Alex", accountDate),
			CreateAuthor("mira", "Mira", accountDate),
			CreateAuthor("sam", "Sam", accountDate),
			.. Enumerable.Range(4, DemoUserCount - 3).Select(number =>
				CreateAuthor($"{number:D3}", $"Demo Artist {number}", accountDate))
		];
		var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
		foreach (var author in authors)
		{
			var result = await userManager.CreateAsync(author, DemoPassword);
			if (!result.Succeeded)
				throw new InvalidOperationException($"Could not create demo user {author.UserName}. " +
					string.Join(" ", result.Errors.Select(error => error.Description)));
		}

		var images = wallpapers.Select(wallpaper => wallpaper.Image).ToArray();
		var wallpaperIds = images.Select(image => image.Id).ToArray();
		var existingImageIds = (await context.Images.Where(image => wallpaperIds.Contains(image.Id))
			.Select(image => image.Id).ToListAsync()).ToHashSet();
		context.Images.AddRange(images.Where(image => !existingImageIds.Contains(image.Id)));

		await context.SaveChangesAsync();
		context.ChangeTracker.Clear();
		await SeedPostsAsync(context, transaction, authors, wallpapers, earliestPostDate, latestPostDate);
		await transaction.CommitAsync();
	}

	private static async Task<(string Caption, Image Image)[]> LoadWallpapersAsync(DateTime createdAt)
	{
		var path = Path.Combine(AppContext.BaseDirectory, "Seeding", "wallpapers.seed.zip");
		using var archive = ZipFile.OpenRead(path);
		var wallpapers = new List<(string Caption, Image Image)>(archive.Entries.Count);
		foreach (var entry in archive.Entries)
		{
			var fileName = entry.Name;
			var format = Path.GetExtension(fileName) switch
			{
				".jpg" or ".jpeg" => "jpeg",
				".png" => "png",
				_ => throw new InvalidDataException($"Unsupported wallpaper format: {fileName}")
			};
			var bytes = new byte[checked((int)entry.Length)];
			using var stream = entry.Open();
			await stream.ReadExactlyAsync(bytes);

			var fileKey = SHA256.HashData(Encoding.UTF8.GetBytes($"ReArt.WallpaperSeed/{fileName}"));
			var image = new Image
			{
				Id = new Guid(fileKey.AsSpan(0, 16)),
				Format = format,
				Base64Data = Convert.ToBase64String(bytes),
				CreatedAt = createdAt
			};
			var caption = Path.GetFileNameWithoutExtension(fileName).Replace('-', ' ').Replace('_', ' ');
			wallpapers.Add((caption, image));
		}

		return wallpapers.ToArray();
	}

	private static async Task SeedPostsAsync(
		DataContext context,
		IDbContextTransaction transaction,
		AppUser[] authors,
		(string Caption, Image Image)[] wallpapers,
		DateTime earliestPostDate,
		DateTime latestPostDate)
	{
		var random = new Random(0);
		var userIds = authors.Select(author => author.Id).ToArray();
		var images = wallpapers.Select(wallpaper => wallpaper.Image).ToArray();
		var postDateRangeSeconds = (int)(latestPostDate - earliestPostDate).TotalSeconds;

		// Reuse one SQLite command for the hundreds of thousands of like rows.
		await using var insertLike = ((SqliteConnection)context.Database.GetDbConnection()).CreateCommand();
		insertLike.Transaction = (SqliteTransaction)transaction.GetDbTransaction();
		insertLike.CommandText = "INSERT INTO Likes (Id, CreatedAt, UserId, PostId) VALUES ($id, $createdAt, $userId, $postId)";
		var likeId = insertLike.Parameters.Add("$id", SqliteType.Text);
		var likeDate = insertLike.Parameters.Add("$createdAt", SqliteType.Text);
		var likerId = insertLike.Parameters.Add("$userId", SqliteType.Text);
		var likedPostId = insertLike.Parameters.Add("$postId", SqliteType.Text);
		insertLike.Prepare();

		foreach (var author in authors)
		{
			context.Attach(author);
			context.Images.AttachRange(images);
			var posts = new Post[random.Next(5, 101)];
			for (var index = 0; index < posts.Length; index++)
			{
				var wallpaper = wallpapers[random.Next(wallpapers.Length)];
				posts[index] = new Post
				{
					Body = wallpaper.Caption,
					CreatedAt = earliestPostDate.AddSeconds(random.Next(postDateRangeSeconds + 1)),
					User = author,
					Image = wallpaper.Image
				};
			}

			context.Posts.AddRange(posts);
			await context.SaveChangesAsync();
			context.ChangeTracker.Clear();

			foreach (var post in posts)
			{
				random.Shuffle(userIds);
				var likeCount = random.Next(2, userIds.Length + 1);
				likedPostId.Value = post.Id;
				for (var index = 0; index < likeCount; index++)
				{
					likeId.Value = Guid.NewGuid();
					likeDate.Value = post.CreatedAt.AddSeconds(index + 1);
					likerId.Value = userIds[index];
					await insertLike.ExecuteNonQueryAsync();
				}
			}
		}
	}

	private static AppUser CreateAuthor(string name, string displayName, DateTime createdAt) => new()
	{
		UserName = $"reart.demo.{name}",
		Email = $"reart.demo.{name}@example.test",
		DisplayName = displayName,
		CreatedAt = createdAt
	};
}
