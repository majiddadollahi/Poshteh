using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Queries;

/// <summary>Quick lookup (e.g. an autocomplete) over active users; returns at most 20 rows.</summary>
internal sealed record SearchUsersQuery(string? Text) : IQuery<IReadOnlyList<UserSearchResultDto>>;
