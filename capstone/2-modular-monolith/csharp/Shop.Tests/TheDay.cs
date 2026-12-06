using Shop.Ordering;
using Shop.Payments;
using Shop.Platform;
using Shop.Reporting;
using Shop.Stock;
using Xunit;

namespace Shop.Tests;

// The scripted day, as assertions against a real database. Needs: docker compose up -d --wait.
// Tests in one class run one after another, which matters because they share the database.
public class TheDay
{
    static async Task<Db> FreshShop()
    {
        var db = await Db.Connect();
        await db.Reset();
        return db;
    }

    [Fact]
    public async Task A_sale_takes_stock_and_money()
    {
        await using var db = await FreshShop();
        Assert.Equal("confirmed", await OrderingApi.Checkout(db, 3141, "maya", "LL-POUR-SET", "4242-0001"));
        Assert.Contains("LL-POUR-SET 2", await StockApi.Levels(db));
        Assert.Equal("1 orders paid, $64.50", await ReportingApi.SalesReport(db));
    }

    [Fact]
    public async Task Sold_out_charges_nothing()
    {
        await using var db = await FreshShop();
        await OrderingApi.Checkout(db, 2718, "leo", "LL-LINEN-THROW", "4242-0002");
        Assert.Equal("sold out, not charged", await OrderingApi.Checkout(db, 2719, "maya", "LL-LINEN-THROW", "4242-0001"));
        Assert.Equal("none", await PaymentsApi.StatusOf(db, 2719));
    }

    [Fact]
    public async Task A_declined_card_gives_the_stock_back()
    {
        await using var db = await FreshShop();
        Assert.Equal("card declined, nothing reserved", await OrderingApi.Checkout(db, 2720, "leo", "LL-OAK-LADLE", PaymentsApi.DeclinedCard));
        Assert.Contains("LL-OAK-LADLE 5", await StockApi.Levels(db));
        Assert.Equal(0, await OrderingApi.ConfirmedCount(db));
    }

    [Fact]
    public async Task The_database_refuses_a_read_across_modules()
    {
        await using var db = await FreshShop();
        Assert.Equal("refused by the database (42501)", await OrderingApi.CartCheckTheOldWay(db, "LL-OAK-LADLE"));
    }

    [Fact]
    public async Task Stock_can_change_shape_without_breaking_checkout()
    {
        await using var db = await FreshShop();
        await StockApi.CountPerRegion(db);
        Assert.Equal("confirmed", await OrderingApi.Checkout(db, 2721, "maya", "LL-OAK-LADLE", "4242-0001"));
        Assert.Contains("LL-OAK-LADLE 4", await StockApi.Levels(db));
    }
}
