using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Initial.Queries;

/// <summary>Lets a client decide whether to show its setup screen.</summary>
internal sealed record GetInitialSetupStatusQuery : IQuery<InitialSetupStatusDto>;
