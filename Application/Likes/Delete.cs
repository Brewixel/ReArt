using Application.Core;
using Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Application.Likes
{
    public class Delete
    {
        public class Command : IRequest<Result<LikesInfo>>
		{
			public Guid PostId { get; set; }
		}

		public class Handler : IRequestHandler<Command, Result<LikesInfo>>
		{
			private readonly DataContext _context;
			private readonly IUserAccessor _userAccessor;

			public Handler(DataContext context, IUserAccessor userAccessor)
			{
				_context = context;
				_userAccessor = userAccessor;
			}

			public async Task<Result<LikesInfo>> Handle(Command request, CancellationToken cancellationToken)
			{
				var userId = _userAccessor.GetUserId();
				await _context.Likes
					.Where(like => like.PostId == request.PostId && like.UserId == userId)
					.ExecuteDeleteAsync(cancellationToken);

				return await PostLikes.GetInfoAsync(_context, request.PostId, userId, cancellationToken);
			}
		}
	}
}
