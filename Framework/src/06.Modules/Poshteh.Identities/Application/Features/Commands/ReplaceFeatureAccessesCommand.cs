using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Features.Commands;

internal sealed record ReplaceFeatureAccessesCommand(long ActorUserId, long FeatureId, IReadOnlyList<long> AccessIds) : IdentityCommand<Unit>(ActorUserId);
