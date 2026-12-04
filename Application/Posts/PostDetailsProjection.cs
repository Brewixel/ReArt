using System.Linq.Expressions;
using Application.Images;
using Application.Likes;
using Application.Users;
using Domain;

namespace Application.Posts;

internal static class PostDetailsProjection
{
	public static Expression<Func<Post, PostDetailsDto>> ForUser(string userId)
	{
		return post => new PostDetailsDto
		{
			Id = post.Id,
			Body = post.Body,
			CreatedAt = post.CreatedAt,
			User = post.User == null ? null : new UserDetailsDto
			{
				Id = post.User.Id,
				DisplayName = post.User.DisplayName,
				CreatedAt = post.User.CreatedAt,
				Email = post.User.Email,
				Bio = post.User.Bio
			},
			Image = post.Image == null ? null : new ImageDto
			{
				Format = post.Image.Format,
				Base64Data = post.Image.Base64Data
			},
			LikesInfo = new LikesInfo
			{
				Count = post.Likes.Count(),
				IsLiked = post.Likes.Any(like => like.UserId == userId)
			}
		};
	}
}
