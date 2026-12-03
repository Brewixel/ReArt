using Application.Core;
using Application.Interfaces;
using AutoMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Application.Posts
{
	public class List
	{
		public class Query : IRequest<Result<CursorPage<PostDetailsDto>>>
		{
			public PostQueryParams Params { get; set; } = new();
		}

		public class Handler : IRequestHandler<Query, Result<CursorPage<PostDetailsDto>>>
		{
			private readonly DataContext _context;
			private readonly IMapper _mapper;
			private readonly IUserAccessor _userAccessor;

			public Handler(DataContext context, IMapper mapper, IUserAccessor userAccessor)
			{
				_context = context;
				_mapper = mapper;
				_userAccessor = userAccessor;
			}

			public async Task<Result<CursorPage<PostDetailsDto>>> Handle(Query request, CancellationToken cancellationToken)
			{
				var parameters = request.Params;
				if (parameters.PageSize is < 1 or > 100)
					return Result<CursorPage<PostDetailsDto>>.Failure("PageSize must be between 1 and 100.");
				if (parameters.Sort != PostSort.Newest)
					return Result<CursorPage<PostDetailsDto>>.Failure("Unsupported post sort order.");

				var query = _context.Posts.AsNoTracking();
				if (parameters.Cursor is not null)
				{
					var cursor = PostCursor.Decode(parameters.Cursor);
					if (cursor is null || cursor.Sort != parameters.Sort)
						return Result<CursorPage<PostDetailsDto>>.Failure("Invalid cursor for the requested post sort order.");

					query = query.Where(post => post.CreatedAt < cursor.CreatedAt ||
						(post.CreatedAt == cursor.CreatedAt && post.Id.CompareTo(cursor.Id) < 0));
				}

				var posts = await query
					.OrderByDescending(post => post.CreatedAt)
					.ThenByDescending(post => post.Id)
					.Take(parameters.PageSize + 1)
					.Include(x => x.User)
					.Include(x => x.Image)
					.Include(x => x.Likes)
					.ToListAsync(cancellationToken);

				var hasNextPage = posts.Count > parameters.PageSize;
				if (hasNextPage)
					posts.RemoveAt(parameters.PageSize);

				var userId = _userAccessor.GetUserId();
				var items = new List<PostDetailsDto>(posts.Count);
				foreach (var post in posts)
				{
					var postDto = _mapper.Map<PostDetailsDto>(post);
					postDto.LikesInfo = new Likes.LikesInfo
					{
						Count = post.Likes?.Count ?? 0,
						IsLiked = post.Likes?.Any(x => x.UserId == userId) ?? false,
					};
					items.Add(postDto);
				}

				var nextCursor = hasNextPage
					? new PostCursor(posts[^1].CreatedAt.ToUniversalTime(), posts[^1].Id, parameters.Sort).Encode()
					: null;
				return Result<CursorPage<PostDetailsDto>>.Success(new CursorPage<PostDetailsDto>(items, nextCursor, hasNextPage));
			}
		}
	}
}
