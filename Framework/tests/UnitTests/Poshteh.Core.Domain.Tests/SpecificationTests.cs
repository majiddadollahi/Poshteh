using Poshteh.Core.Domain;

namespace Poshteh.Core.Domain.Tests;

public sealed class SpecificationTests
{
    [Fact]
    public void Ensure_ReturnsTheCandidate_WhenSatisfied()
    {
        var result = 20.Ensure(new AdultSpecification());

        Assert.True(result.IsSuccess);
        Assert.Equal(20, result.Value);
    }

    [Fact]
    public void Ensure_FailsWithTheSpecificationReason()
    {
        var result = 12.Ensure(new AdultSpecification());

        Assert.True(result.IsFailure);
        Assert.Equal("Specification.NotSatisfied", result.Error.Code);
        Assert.Equal("Must be at least 18.", result.FailureReason);
    }

    [Fact]
    public void Ensure_UsesADefaultReason_WhenTheSpecificationHasNone()
    {
        var result = 3.Ensure(new EvenSpecification());

        Assert.Equal("Specification validation failed.", result.FailureReason);
    }

    [Fact]
    public void Specification_ConvertsToAPredicate()
    {
        Func<int, bool> isEven = new EvenSpecification();

        Assert.Equal([2, 4], new[] { 1, 2, 3, 4 }.Where(isEven));
        Assert.Null(new EvenSpecification().Reason);
    }

    private sealed class AdultSpecification : Specification<int>
    {
        public override string? Reason => "Must be at least 18.";

        public override bool IsSatisfiedBy(int candidate) => candidate >= 18;
    }

    private sealed class EvenSpecification : Specification<int>
    {
        public override bool IsSatisfiedBy(int candidate) => candidate % 2 == 0;
    }
}
