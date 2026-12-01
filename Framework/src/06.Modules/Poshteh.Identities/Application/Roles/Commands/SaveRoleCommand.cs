using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Roles.Commands;

/// <summary>Creates a role (<paramref name="RoleId"/> is <see langword="null"/>) or updates its name and description.</summary>
internal sealed record SaveRoleCommand(long ActorUserId, long? RoleId, string Name, string? Description) : IdentityCommand<RoleDto>(ActorUserId);
