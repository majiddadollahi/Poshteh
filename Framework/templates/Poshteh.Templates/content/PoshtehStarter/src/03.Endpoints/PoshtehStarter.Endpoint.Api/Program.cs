using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Endpoint.Api.DependencyInjection;
using Poshteh.Infra.Data.Sql.Command.DependencyInjection;
using Poshteh.Infra.Data.Sql.Query.DependencyInjection;
#if (WithIdentities)
using Microsoft.AspNetCore.Authentication;
using Poshteh.Identities.Registration;
#endif
using PoshtehStarter.Core.ApplicationService.Ordering.Commands;
using PoshtehStarter.Core.Contract.Ordering;
using PoshtehStarter.Infra.Data.Sql.Command.DBContexts;
using PoshtehStarter.Infra.Data.Sql.Command.Repositories;
using PoshtehStarter.Infra.Data.Sql.Query.DBContexts;
using PoshtehStarter.Infra.Data.Sql.Query.Repositories;
#if (WithIdentities)
using PoshtehStarter.Endpoint.Api.Authentication;
#endif

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

// Write side (aggregates + Unit of Work + Outbox) and read side (no-tracking read models) share one SQL Server database.
// For PostgreSQL use AddPostgresCommandPersistence/AddPostgresQueryPersistence (and regenerate the migrations).
builder.Services.AddSqlServerCommandPersistence<OrderingDbContext>(connectionString);
builder.Services.AddSqlServerQueryPersistence<OrderingQueryDbContext>(connectionString);

builder.Services.AddScoped<IOrderCommandRepository, OrderCommandRepository>();
builder.Services.AddScoped<IOrderQueryRepository, OrderQueryRepository>();

builder.Services.AddApplicationService(typeof(CreateOrderCommandHandler).Assembly);
builder.Services.AddEndpointApi();

#if (WithIdentities)
// Identities: management APIs for users, roles, features and accesses under /identity (Identities:RoutePrefix).
// The module never authenticates anyone. Replace NoAuthenticationHandler with your real scheme (JWT, cookie, ...)
// and tighten the IdentityAdmin policy; until then every Identities endpoint answers 401.
builder.Services.AddAuthentication(NoAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, NoAuthenticationHandler>(NoAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorization(options => options.AddPolicy("IdentityAdmin", policy => policy.RequireAuthenticatedUser()));
builder.Services.AddPoshtehIdentities(builder.Configuration);

#endif
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
    dbContext.Database.Migrate();
}

#if (WithIdentities)
app.UseAuthentication();
app.UseAuthorization();

#endif
app.MapControllers();

app.Run();
