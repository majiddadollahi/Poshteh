using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Tests.Behaviors;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task Handle_CollectsEverySyncAndAsyncFailure()
    {
        var asyncValidator = new AsyncFailureValidator { Code = "Validation.Third" };
        var services = new ServiceCollection()
            .AddSingleton<IValidator<TestRequest>>(new FailureValidator { Code = "Validation.First" })
            .AddSingleton<IValidator<TestRequest>>(new FailureValidator { Code = "Validation.Second" })
            .AddSingleton<IAsyncValidator<TestRequest>>(asyncValidator)
            .BuildServiceProvider();
        var behavior = new ValidationBehavior<TestRequest, string>(
            services,
            NullLogger<ValidationBehavior<TestRequest, string>>.Instance);
        var handlerCalled = false;

        var result = await behavior.Handle(
            new TestRequest(),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success("handled"));
            });

        Assert.True(result.IsFailure);
        Assert.False(handlerCalled);
        Assert.True(asyncValidator.Called);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(ValidationBehavior<TestRequest, string>.MultipleErrorsCode, result.Error.Code);
        Assert.Equal(
            ["Validation.First", "Validation.Second", "Validation.Third"],
            result.Error.Args.Cast<string>());
    }

    [Fact]
    public async Task Handle_OneFailure_PreservesOriginalError()
    {
        var expected = new Error("Order.NotFound", ErrorType.NotFound);
        var services = new ServiceCollection()
            .AddSingleton<IValidator<TestRequest>>(new StaticValidator { ValidationResult = Result.Failure(expected) })
            .BuildServiceProvider();
        var behavior = new ValidationBehavior<TestRequest, string>(
            services,
            NullLogger<ValidationBehavior<TestRequest, string>>.Instance);

        var result = await behavior.Handle(new TestRequest(), () => Task.FromResult(Result.Success("handled")));

        Assert.Same(expected, result.Error);
    }

    private sealed record TestRequest;

    private sealed class FailureValidator : IValidator<TestRequest>
    {
        public string Code { get; init; } = "Validation.Failure";

        public Result Validate(TestRequest request) => Result.Failure(new Error(Code, ErrorType.Validation));
    }

    private sealed class StaticValidator : IValidator<TestRequest>
    {
        public Result ValidationResult { get; init; } = Result.Success();

        public Result Validate(TestRequest request) => ValidationResult;
    }

    private sealed class AsyncFailureValidator : IAsyncValidator<TestRequest>
    {
        public string Code { get; init; } = "Validation.AsyncFailure";
        public bool Called { get; private set; }

        public Task<Result> ValidateAsync(TestRequest request, CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.FromResult(Result.Failure(new Error(Code, ErrorType.Validation)));
        }
    }
}
