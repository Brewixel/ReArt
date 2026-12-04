using Application.Core;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Application.Likes;

internal static class PostLikes
{
	public static async Task<Result<LikesInfo>> GetInfoAsync(
		DataContext context, Guid postId, string userId, CancellationToken cancellationToken)
	{
		var info = await context.Posts
			.Where(post => post.Id == postId)
			.Select(post => new LikesInfo
			{
				Count = post.Likes.Count(),
				IsLiked = post.Likes.Any(like => like.UserId == userId)
			})
			.FirstOrDefaultAsync(cancellationToken);

		return info == null
			? Result<LikesInfo>.Failure($"Post with Id {postId} doesn't exist")
			: Result<LikesInfo>.Success(info);
	}
}
