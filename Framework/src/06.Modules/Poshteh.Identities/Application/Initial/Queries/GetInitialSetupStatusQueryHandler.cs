using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Initial.Queries;

internal sealed class GetInitialSetupStatusQueryHandler(IdentitiesDbContext dbContext, IOptions<IdentitiesOptions> options)
    : IQueryHandler<GetInitialSetupStatusQuery, InitialSetupStatusDto>
{
    public async Task<Result<InitialSetupStatusDto>> Handle(GetInitialSetupStatusQuery query, CancellationToken cancellationToken = default)
    {
        // A database with pending migrations may not have the tables yet; it cannot hold any data either.
        var isInitialized = !(await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).Any() &&
            (await dbContext.Users.AnyAsync(cancellationToken) ||
             await dbContext.Roles.AnyAsync(cancellationToken) ||
             await dbContext.Features.AnyAsync(cancellationToken) ||
             await dbContext.Accesses.AnyAsync(cancellationToken));

        return Result.Success(new InitialSetupStatusDto(isInitialized, !string.IsNullOrWhiteSpace(options.Value.SetupKey)));
    }
}
