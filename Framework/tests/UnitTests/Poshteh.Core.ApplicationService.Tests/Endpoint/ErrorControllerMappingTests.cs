using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.Localization;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.ApplicationService.Tests.Localization.Json;
using Poshteh.Core.Contract.Localization;
using Poshteh.Core.Domain;
using Poshteh.Endpoint.Api.Controllers;

namespace Poshteh.Core.ApplicationService.Tests.Endpoint;

public sealed class ErrorControllerMappingTests
{
    [Fact]
    public async Task HandlerException_Returns500_FromBothControllerBases()
    {
        var behavior = new ExceptionHandlingBehavior<TestQuery, string>(
            NullLogger<ExceptionHandlingBehavior<TestQuery, string>>.Instance,
            new MessageLocalizationOptions { UnexpectedErrorCode = "Common.UnexpectedError" });
        var failure = await behavior.Handle(
            new TestQuery(),
            () => throw new InvalidOperationException("internal detail"));

        var services = new ServiceCollection();
        var localizer = TestJsonCatalog.CreateLocalizer("en");
        services.AddSingleton<IMessageLocalizer>(localizer);
        services.AddSingleton<IJsonMessageLocalizer>(localizer);
        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };

        var apiController = new TestApiController
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var apiResult = Assert.IsType<ObjectResult>(apiController.Handle(failure));
        Assert.Equal(StatusCodes.Status500InternalServerError, apiResult.StatusCode);

        var problemController = new TestProblemController(new StubCommandDispatcher(), new StubQueryDispatcher(failure))
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var problemResult = await problemController.Query(new TestQuery());
        Assert.Equal(
            StatusCodes.Status500InternalServerError,
            Assert.IsAssignableFrom<IStatusCodeHttpResult>(problemResult).StatusCode);
    }

    private sealed record TestQuery : IQuery<string>;

    private sealed class TestApiController : BaseApiController
    {
        public IActionResult Handle(Result<string> result) => HandleResult(result);
    }

    private sealed class TestProblemController(ICommandDispatcher commands, IQueryDispatcher queries)
        : BaseController(commands, queries)
    {
        public Task<IResult> Query(IQuery<string> query) => ExecuteQuery(query);
    }

    private sealed class StubQueryDispatcher(Result<string> result) : IQueryDispatcher
    {
        public Task<Result<TResponse>> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            Task.FromResult((Result<TResponse>)(object)result);
    }

    private sealed class StubCommandDispatcher : ICommandDispatcher
    {
        public Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
