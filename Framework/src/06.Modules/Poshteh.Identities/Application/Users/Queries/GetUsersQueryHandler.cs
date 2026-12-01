using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Common;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed class GetUsersQueryHandler(IdentitiesDbContext dbContext, IOptions<IdentitiesOptions> options)
    : IQueryHandler<GetUsersQuery, IdentityPage<UserListItemDto>>
{
    public async Task<Result<IdentityPage<UserListItemDto>>> Handle(GetUsersQuery query, CancellationToken cancellationToken = default)
    {
        var page = IdentitiesReadModels.ClampPage(query.Page);
        var pageSize = IdentitiesReadModels.ClampPageSize(query.PageSize, options.Value.MaxPageSize);

        var users = dbContext.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            users = users.Where(user =>
                user.UserName!.Contains(search) ||
                (user.Email != null && user.Email.Contains(search)) ||
                (user.PhoneNumber != null && user.PhoneNumber.Contains(search)) ||
                user.FirstName.Contains(search) ||
                user.LastName.Contains(search));
        }

        if (query.IsActive is { } isActive)
        {
            users = users.Where(user => user.IsActive == isActive);
        }

        if (query.RoleId is { } roleId)
        {
            users = users.Where(user => user.UserRoles.Any(link => link.RoleId == roleId));
        }

        var total = await users.CountAsync(cancellationToken);
        var rows = await users
            .OrderBy(user => user.UserName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(user => new
            {
                user.Id,
                user.UserName,
                user.Email,
                user.PhoneNumber,
                user.FirstName,
                user.LastName,
                user.IsActive,
                user.RegisteredAt,
                user.LastSignInAt,
                Roles = user.UserRoles.Select(link => link.Role.Name!).OrderBy(name => name).ToList()
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row =>
        {
            var fullName = $"{row.FirstName} {row.LastName}".Trim();
            return new UserListItemDto(row.Id, row.UserName ?? string.Empty, row.Email, row.PhoneNumber,
                fullName.Length > 0 ? fullName : row.UserName ?? string.Empty, row.IsActive, row.RegisteredAt, row.LastSignInAt, row.Roles);
        }).ToList();

        return Result.Success(new IdentityPage<UserListItemDto>(items, total, page, pageSize));
    }
}
