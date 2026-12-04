using Application.Core;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Application.Posts
{
	public class Details
	{
		public class Query : IRequest<Result<PostDetailsDto>>
		{
			public Guid Id { get; set; }
		}

		public class Handler : IRequestHandler<Query, Result<PostDetailsDto>>
		{
			private readonly DataContext _context;
			private readonly IUserAccessor _userAccessor;

			public Handler(DataContext context, IUserAccessor userAccessor)
			{
				_context = context;
				_userAccessor = userAccessor;
			}

			public async Task<Result<PostDetailsDto>> Handle(Query request, CancellationToken cancellationToken)
			{
				var userId = _userAccessor.GetUserId();

				var postDto = await _context.Posts
					.Where(post => post.Id == request.Id)
					.Select(PostDetailsProjection.ForUser(userId))
					.FirstOrDefaultAsync(cancellationToken);

				return Result<PostDetailsDto>.Success(postDto);
			}
		}
	}
}
