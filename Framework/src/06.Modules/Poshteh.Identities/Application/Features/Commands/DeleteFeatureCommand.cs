using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Features.Commands;

internal sealed record DeleteFeatureCommand(long ActorUserId, long FeatureId) : IdentityCommand<Unit>(ActorUserId);
