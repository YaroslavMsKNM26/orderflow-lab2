using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class BasketTests
{
    private static Product Stapler() => new() { Id = 6, Name = "Stapler", Price = 12.90m };
    private static Product DeskLamp() => new() { Id = 8, Name = "Desk lamp", Price = 45.00m };

    // ---------- Pre-conditions ----------

    [Fact]
    public void Adding_no_product_is_refused()
    {
        var sut = new Basket();

        var act = () => sut.Add(null!, 1);

        act.Should().Throw<ArgumentNullException>().WithParameterName("product");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Adding_a_quantity_below_1_is_refused(int quantity)
    {
        var sut = new Basket();

        var act = () => sut.Add(Stapler(), quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
    }

    [Fact]
    public void Adding_a_product_with_a_negative_price_is_refused()
    {
        var sut = new Basket();

        var act = () => sut.Add(new Product { Id = 1, Name = "Broken", Price = -5m }, 1);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("product");
    }

    [Fact]
    public void Adding_a_quantity_that_would_overflow_the_line_is_refused()
    {
        var sut = new Basket();
        sut.Add(Stapler(), int.MaxValue);

        var act = () => sut.Add(Stapler(), 1);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
        sut.Lines.Single().Quantity.Should().Be(int.MaxValue, "a refused call leaves the basket unchanged");
    }

    [Fact]
    public void Changing_the_quantity_of_a_product_not_in_the_basket_is_refused()
    {
        var sut = new Basket();

        var act = () => sut.ChangeQuantity(6, 3);

        act.Should().Throw<ArgumentException>().WithParameterName("productId");
    }

    [Fact]
    public void Changing_a_quantity_to_zero_is_refused()
    {
        var sut = new Basket();
        sut.Add(Stapler(), 2);

        var act = () => sut.ChangeQuantity(6, 0);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
        sut.Lines.Single().Quantity.Should().Be(2, "a refused call leaves the basket unchanged");
    }

    // ---------- Post-conditions, through the observable state ----------

    [Fact]
    public void Adding_the_same_product_twice_keeps_one_line_with_both_quantities()
    {
        var sut = new Basket();

        sut.Add(Stapler(), 2);
        sut.Add(Stapler(), 3);

        sut.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public void The_item_count_and_subtotal_cover_every_line()
    {
        var sut = new Basket();
        sut.Add(Stapler(), 2);

        sut.Add(DeskLamp(), 1);

        sut.ItemCount.Should().Be(3);
        sut.Subtotal.Should().Be(70.80m, "2 × 12.90 + 1 × 45.00");
    }

    [Fact]
    public void Changing_a_quantity_sets_it_and_leaves_the_other_lines_alone()
    {
        var sut = new Basket();
        sut.Add(Stapler(), 2);
        sut.Add(DeskLamp(), 1);

        sut.ChangeQuantity(6, 7);

        sut.Lines.Select(l => (l.ProductName, l.Quantity)).Should().Equal(("Stapler", 7), ("Desk lamp", 1));
    }

    [Fact]
    public void Removing_a_product_takes_its_line_out()
    {
        var sut = new Basket();
        sut.Add(Stapler(), 2);
        sut.Add(DeskLamp(), 1);

        bool removed = sut.Remove(6);

        removed.Should().BeTrue();
        sut.Lines.Should().ContainSingle().Which.ProductName.Should().Be("Desk lamp");
    }

    [Fact]
    public void Removing_a_product_not_in_the_basket_changes_nothing_and_says_so()
    {
        var sut = new Basket();
        sut.Add(Stapler(), 2);

        bool removed = sut.Remove(8);

        removed.Should().BeFalse();
        sut.Lines.Should().ContainSingle();
    }
}
