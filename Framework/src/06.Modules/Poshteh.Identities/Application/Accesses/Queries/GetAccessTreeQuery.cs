using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Accesses.Queries;

internal sealed record GetAccessTreeQuery : IQuery<IReadOnlyList<AccessSourceNodeDto>>;
