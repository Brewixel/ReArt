using Application.Core;
using Application.Interfaces;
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
			private readonly IUserAccessor _userAccessor;

			public Handler(DataContext context, IUserAccessor userAccessor)
			{
				_context = context;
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

				var userId = _userAccessor.GetUserId();

				var items = await query
					.OrderByDescending(post => post.CreatedAt)
					.ThenByDescending(post => post.Id)
					.Take(parameters.PageSize + 1)
					.Select(PostDetailsProjection.ForUser(userId))
					.ToListAsync(cancellationToken);

				var hasNextPage = items.Count > parameters.PageSize;
				if (hasNextPage)
					items.RemoveAt(parameters.PageSize);

				var nextCursor = hasNextPage
					? new PostCursor(items[^1].CreatedAt.ToUniversalTime(), items[^1].Id, parameters.Sort).Encode()
					: null;
				return Result<CursorPage<PostDetailsDto>>.Success(new CursorPage<PostDetailsDto>(items, nextCursor, hasNextPage));
			}
		}
	}
}
