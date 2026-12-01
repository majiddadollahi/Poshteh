using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed class SearchUsersQueryHandler(IdentitiesDbContext dbContext)
    : IQueryHandler<SearchUsersQuery, IReadOnlyList<UserSearchResultDto>>
{
    private const int MaxResults = 20;

    public async Task<Result<IReadOnlyList<UserSearchResultDto>>> Handle(SearchUsersQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.Text))
        {
            return Result.Success<IReadOnlyList<UserSearchResultDto>>([]);
        }

        var text = query.Text.Trim();
        var rows = await dbContext.Users.AsNoTracking()
            .Where(user => user.IsActive && (
                user.UserName!.Contains(text) ||
                (user.Email != null && user.Email.Contains(text)) ||
                user.FirstName.Contains(text) ||
                user.LastName.Contains(text)))
            .OrderBy(user => user.UserName)
            .Take(MaxResults)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<UserSearchResultDto>>(
            rows.Select(user => new UserSearchResultDto(user.Id, user.UserName ?? string.Empty, user.DisplayName, user.Email)).ToList());
    }
}
