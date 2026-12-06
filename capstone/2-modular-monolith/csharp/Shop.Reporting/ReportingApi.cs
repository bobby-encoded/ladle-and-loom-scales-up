using Shop.Platform;
using Shop.Reporting.SalesReport;

namespace Shop.Reporting;

// The reporting module's interface. Reporting owns no tables; it asks the modules that do.
public static class ReportingApi
{
    public static Task<string> SalesReport(Db db) => WeeklySales.Run(db);
}
