using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Application.Me.Queries;

internal sealed class GetAccessVersionQueryHandler(IIdentityPermissionService permissions) : IQueryHandler<GetAccessVersionQuery, AccessVersionDto>
{
    public async Task<Result<AccessVersionDto>> Handle(GetAccessVersionQuery query, CancellationToken cancellationToken = default) =>
        Result.Success(new AccessVersionDto(await permissions.GetAccessVersionAsync(cancellationToken)));
}
