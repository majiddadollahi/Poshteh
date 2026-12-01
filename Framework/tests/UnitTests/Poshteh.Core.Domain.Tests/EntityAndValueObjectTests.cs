using Poshteh.Core.Domain;

namespace Poshteh.Core.Domain.Tests;

public sealed class EntityAndValueObjectTests
{
    [Fact]
    public void Entities_AreEqualOnlyWithTheSameTypeAndAPersistedId()
    {
        var first = Order.WithId(7);
        var same = Order.WithId(7);
        var other = Order.WithId(8);
        var otherType = Invoice.WithId(7);

        Assert.Equal(first, same);
        Assert.True(first == same);
        Assert.NotEqual(first, other);
        Assert.True(first != other);
        Assert.False(first.Equals(otherType));
        Assert.False(first.Equals((object?)null));
        Assert.False(first == null);
        Assert.True((Order?)null == null);
    }

    [Fact]
    public void TransientEntities_AreEqualOnlyToThemselves()
    {
        var first = Order.WithId(0);
        var second = Order.WithId(0);

        Assert.Equal(first, first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void HashCode_StaysStableWhenTheIdIsAssigned()
    {
        var order = Order.WithId(0);
        var set = new HashSet<Order> { order };
        var before = order.GetHashCode();

        order.Assign(42);

        Assert.Equal(before, order.GetHashCode());
        Assert.Contains(order, set);
    }

    [Fact]
    public void AggregateRoot_CollectsAndClearsEvents_AndReturnsASnapshot()
    {
        var order = Order.WithId(1);
        order.Place();
        order.Place();

        var snapshot = order.Events();
        Assert.Equal(2, snapshot.Count);
        Assert.All(snapshot, domainEvent => Assert.IsType<OrderPlaced>(domainEvent));

        order.ClearDomainEvents();
        Assert.Empty(order.Events());
        Assert.Equal(2, snapshot.Count);
    }

    [Fact]
    public void DomainEvent_RecordsWhenItOccurredInUtc()
    {
        var before = DateTime.UtcNow;
        var domainEvent = new OrderPlaced();

        Assert.InRange(domainEvent.OccurredOn, before, DateTime.UtcNow);
    }

    [Fact]
    public void ValueObjects_AreEqualByComponents_AndHashTheSame()
    {
        var first = new Money(10.5m, "IRR");
        var same = new Money(10.5m, "IRR");

        Assert.Equal(first, same);
        Assert.True(first == same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, new Money(10.5m, "USD"));
        Assert.True(first != new Money(11m, "IRR"));
        Assert.False(first.Equals(null));
        Assert.True((Money?)null == null);
    }

    [Fact]
    public void ValueObjects_OfDifferentTypes_AreNotEqualEvenWithTheSameComponents()
    {
        Assert.False(new Money(1m, "X").Equals(new Discount(1m, "X")));
    }

    [Fact]
    public void ValueObjects_HandleNullComponents()
    {
        Assert.Equal(new Money(1m, null), new Money(1m, null));
        Assert.NotEqual(new Money(1m, null), new Money(1m, "IRR"));
    }

    [Fact]
    public void Enumeration_ListsItsValues_ComparesByValueAndType()
    {
        var all = Enumeration.GetAll<OrderStatus>().ToList();

        Assert.Equal([OrderStatus.Draft, OrderStatus.Placed], all);
        Assert.Equal(OrderStatus.Placed, OrderStatus.Placed);
        Assert.False(OrderStatus.Draft.Equals(PaymentStatus.Draft)); // same value, different type
        Assert.Equal("Placed", OrderStatus.Placed.ToString());
        Assert.True(OrderStatus.Draft.CompareTo(OrderStatus.Placed) < 0);
        Assert.Equal(1, OrderStatus.Draft.CompareTo("not an enumeration"));
        Assert.Equal(OrderStatus.Draft.GetHashCode(), OrderStatus.Draft.GetHashCode());
        Assert.False(OrderStatus.Draft.Equals(null));
    }

    [Fact]
    public void StronglyTypedId_HasValueEquality_AndPrintsItsValue()
    {
        Assert.Equal(new OrderId(5), new OrderId(5));
        Assert.NotEqual(new OrderId(5), new OrderId(6));
        Assert.Equal("5", new OrderId(5).ToString());
    }

    [Fact]
    public void DomainEventName_RejectsEmptyNames_AndTrims()
    {
        Assert.Equal("Ordering.OrderPlaced", new DomainEventNameAttribute(" Ordering.OrderPlaced ").Name);
        Assert.Throws<ArgumentException>(() => new DomainEventNameAttribute(" "));
    }

    [Fact]
    public void Exceptions_KeepMessageAndCause()
    {
        var cause = new InvalidOperationException("db");

        Assert.Same(cause, new DomainException("broken", cause).InnerException);
        Assert.Equal("broken", new DomainException("broken").Message);
        Assert.Same(cause, new ConcurrencyException(cause).InnerException);
    }

    private sealed class Order : AggregateRoot
    {
        public static Order WithId(long id) => new() { Id = id };

        public void Assign(long id) => Id = id;

        public void Place() => AddDomainEvent(new OrderPlaced());
    }

    private sealed class Invoice : AggregateRoot
    {
        public static Invoice WithId(long id) => new() { Id = id };
    }

    private sealed class OrderPlaced : DomainEvent;

    private sealed class Money(decimal amount, string? currency) : ValueObject
    {
        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return amount;
            yield return currency;
        }
    }

    private sealed class Discount(decimal amount, string? currency) : ValueObject
    {
        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return amount;
            yield return currency;
        }
    }

    private sealed class OrderStatus : Enumeration
    {
        public static readonly OrderStatus Draft = new(1, "Draft");
        public static readonly OrderStatus Placed = new(2, "Placed");

        private OrderStatus(int value, string name) : base(value, name)
        {
        }
    }

    private sealed class PaymentStatus : Enumeration
    {
        public static readonly PaymentStatus Draft = new(1, "Draft");

        private PaymentStatus(int value, string name) : base(value, name)
        {
        }
    }

    private sealed record OrderId(long Value) : StronglyTypedId<long>(Value);
}
