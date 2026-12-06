using Shop.Payments;
using Shop.Platform;

namespace Shop.Reporting.SalesReport;

static class WeeklySales
{
    public static async Task<string> Run(Db db)
    {
        var (count, total) = await PaymentsApi.CapturedTotal(db);
        return $"{count} orders paid, {Db.Money(total)}";
    }
}
