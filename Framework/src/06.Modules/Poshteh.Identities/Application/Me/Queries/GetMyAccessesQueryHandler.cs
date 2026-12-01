using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Permissions;

namespace Poshteh.Identities.Application.Me.Queries;

internal sealed class GetMyAccessesQueryHandler(IdentityPermissionService permissions) : IQueryHandler<GetMyAccessesQuery, MyAccessesDto>
{
    public async Task<Result<MyAccessesDto>> Handle(GetMyAccessesQuery query, CancellationToken cancellationToken = default)
    {
        var snapshot = await permissions.GetSnapshotAsync(query.UserId, cancellationToken);
        var version = await permissions.GetAccessVersionAsync(cancellationToken);

        return Result.Success(new MyAccessesDto(
            query.UserId,
            snapshot.IsAdministrator,
            snapshot.IsDeveloper,
            snapshot.FeatureKeys.Order(StringComparer.Ordinal).ToList(),
            version));
    }
}
