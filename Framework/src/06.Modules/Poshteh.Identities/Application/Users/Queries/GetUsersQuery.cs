using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Common;

namespace Poshteh.Identities.Application.Users.Queries;

/// <param name="Search">Matches user name, e-mail, phone, first or last name (contains).</param>
internal sealed record GetUsersQuery(string? Search, bool? IsActive, long? RoleId, int Page, int PageSize)
    : IQuery<IdentityPage<UserListItemDto>>;
