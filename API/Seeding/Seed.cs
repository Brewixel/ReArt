using Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Persistence;
using System.Security.Cryptography;
using System.Text;

namespace API.Seeding;

internal static partial class Seed
{
	private const string DemoPassword = "ReArtDemo2026!";

	public static async Task RunAsync(IServiceProvider services)
	{
		await using var scope = services.CreateAsyncScope();
		var context = scope.ServiceProvider.GetRequiredService<DataContext>();
		await context.Database.MigrateAsync();

		await using var transaction = await context.Database.BeginTransactionAsync();
		if (await context.Users.AnyAsync() || await context.Posts.AnyAsync())
			return;

		var firstPostDate = DateTime.UtcNow.AddHours(-1);
		var authors = new[]
		{
			CreateAuthor("alex", "Alex", firstPostDate.AddDays(-1)),
			CreateAuthor("mira", "Mira", firstPostDate.AddDays(-1)),
			CreateAuthor("sam", "Sam", firstPostDate.AddDays(-1))
		};
		var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
		foreach (var author in authors)
		{
			var result = await userManager.CreateAsync(author, DemoPassword);
			if (!result.Succeeded)
				throw new InvalidOperationException($"Could not create demo user {author.UserName}. " +
					string.Join(" ", result.Errors.Select(error => error.Description)));
		}

		var index = 0;
		foreach (var (fileName, format, base64Data) in Wallpapers())
		{
			var createdAt = firstPostDate.AddMinutes(-index);
			var fileKey = SHA256.HashData(Encoding.UTF8.GetBytes($"ReArt.WallpaperSeed/{fileName}"));
			context.Posts.Add(new Post
			{
				Id = new Guid(fileKey.AsSpan(0, 16)),
				Body = Path.GetFileNameWithoutExtension(fileName).Replace('-', ' ').Replace('_', ' '),
				CreatedAt = createdAt,
				User = authors[index % authors.Length],
				Image = new Image { Format = format, Base64Data = base64Data, CreatedAt = createdAt }
			});
			index++;
		}

		await context.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	private static AppUser CreateAuthor(string name, string displayName, DateTime createdAt) => new()
	{
		UserName = $"reart.demo.{name}",
		Email = $"reart.demo.{name}@example.test",
		DisplayName = displayName,
		CreatedAt = createdAt
	};
}
