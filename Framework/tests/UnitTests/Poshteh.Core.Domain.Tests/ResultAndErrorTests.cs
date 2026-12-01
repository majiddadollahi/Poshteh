using Poshteh.Core.Domain;

namespace Poshteh.Core.Domain.Tests;

public sealed class ResultAndErrorTests
{
    [Fact]
    public void Success_HasNoError_AndFailure_HasOne()
    {
        var success = Result.Success();
        var failure = Result.Failure(new Error("Order.Invalid", "Bad order"));

        Assert.True(success.IsSuccess);
        Assert.False(success.IsFailure);
        Assert.Equal(Error.None, success.Error);
        Assert.Null(success.FailureReason);

        Assert.True(failure.IsFailure);
        Assert.Equal("Order.Invalid", failure.Error.Code);
        Assert.Equal("Bad order", failure.FailureReason);
    }

    [Fact]
    public void FailureFromCode_CarriesMessageAndArguments()
    {
        var failure = Result.Failure("Order.TooMany", "At most {0} items", 3);

        Assert.Equal("At most {0} items", failure.Error.Message);
        Assert.Equal([3], failure.Error.Args);
        Assert.Equal("At most 3 items", failure.Error.ToString());
    }

    [Fact]
    public void TypedResult_ExposesValueOnlyOnSuccess()
    {
        var success = Result.Success(42);
        var failure = Result.Failure<int>(new Error("Order.NotFound"));
        var fromCode = Result.Failure<int>("Order.Gone", "Gone");

        Assert.Equal(42, success.Value);
        Assert.Throws<InvalidOperationException>(() => failure.Value);
        Assert.Equal("Gone", fromCode.FailureReason);
    }

    [Fact]
    public void Create_AndImplicitConversion_TurnNullIntoNullValueError()
    {
        Result<string> present = "value";
        Result<string> missing = (string?)null;

        Assert.Equal("value", present.Value);
        Assert.True(missing.IsFailure);
        Assert.Equal(Error.NullValue, missing.Error);
        Assert.Equal(ErrorType.Validation, missing.Error.Type);
        Assert.True(Result.Create<string>(null).IsFailure);
    }

    [Fact]
    public void Error_IsEqualByCodeOnly()
    {
        var first = new Error("Order.NotFound", "first message");
        var second = new Error("Order.NotFound", "second message");

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.True(first != new Error("Order.Other"));
        Assert.False(first.Equals((object)"Order.NotFound"));
        Assert.False(first == null);
    }

    [Fact]
    public void Error_WithoutMessage_UsesItsCode_AndWithArgsKeepsArgumentsOutOfTheMessage()
    {
        var plain = new Error("Order.Invalid");
        var withArgs = Error.WithArgs("Order.Limit", 5, "items");

        Assert.Equal("Order.Invalid", plain.Message);
        Assert.Empty(plain.Args);
        Assert.Equal("Order.Limit", withArgs.Message);
        Assert.Equal([5, "items"], withArgs.Args);
    }

    [Theory]
    [InlineData("Order.NotFound", ErrorType.NotFound)]
    [InlineData("Auth.Unauthorized", ErrorType.Unauthorized)]
    [InlineData("Auth.InvalidCredentials", ErrorType.Unauthorized)]
    [InlineData("Order.Edit.Forbidden", ErrorType.Forbidden)]
    [InlineData("Order.AccessDenied", ErrorType.Forbidden)]
    [InlineData("Order.Version.Conflict", ErrorType.Conflict)]
    [InlineData("Order.AlreadyExists", ErrorType.Conflict)]
    [InlineData("Order.Validation.Name", ErrorType.Validation)]
    [InlineData("ApplicationException.Unhandled", ErrorType.Unexpected)]
    [InlineData("Order.Unexpected", ErrorType.Unexpected)]
    [InlineData("order.notfound", ErrorType.NotFound)]
    [InlineData("Order.Rejected", ErrorType.Failure)]
    [InlineData("", ErrorType.Failure)]
    [InlineData(null, ErrorType.Failure)]
    public void InferType_MapsLegacyCodes(string? code, ErrorType expected) =>
        Assert.Equal(expected, Error.InferType(code));

    [Fact]
    public void ExplicitType_WinsOverTheCode()
    {
        var error = new Error("Order.NotFound", ErrorType.Conflict);

        Assert.Equal(ErrorType.Conflict, error.Type);
        Assert.Equal(ErrorType.Conflict, Error.ConcurrencyConflict.Type);
    }

    [Fact]
    public void ResultConstructor_RejectsInconsistentState()
    {
        Assert.Throws<InvalidOperationException>(() => new ProbeResult(true, new Error("X.Failed")));
        Assert.Throws<InvalidOperationException>(() => new ProbeResult(false, Error.None));
    }

    private sealed class ProbeResult(bool isSuccess, Error error) : Result(isSuccess, error);
}
