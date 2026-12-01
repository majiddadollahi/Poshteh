using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed class GetUserByIdQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetUserByIdQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetUserByIdQuery query, CancellationToken cancellationToken = default)
    {
        var user = await IdentitiesReadModels.LoadUserAsync(dbContext, query.UserId, cancellationToken);
        return user is null ? Result.Failure<UserDto>(IdentitiesErrors.UserNotFound) : Result.Success(user);
    }
}
