using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Common;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Application.Accesses.Queries;

internal sealed record GetAccessesQuery(string? Search, string? Source, IdentityAccessMode? Mode, int Page, int PageSize)
    : IQuery<IdentityPage<AccessDto>>;
