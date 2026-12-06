using System.Globalization;
using static Shop;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"Ladle & Loom storefront: {Storefront.Length} pieces of code, {TableOwner.Count} tables,"
    + $" each service up {(ServiceUptime * 100).ToString("F1", CultureInfo.InvariantCulture)}% of the time");
Console.WriteLine("The change: stock is counted per region, so the stock table's shape changes\n");
OneAppNoBoundaries(Storefront);
OneServicePerTable(Storefront);
ModularMonolith(Storefront);
ModularThenExtracted(Storefront);
BoundaryCheck(Storefront);

record Piece(string Name, string Module, string[] Tables)
{
    public string Folder => Name.Split('.')[0];
}

static class Shop
{
    public const double ServiceUptime = 0.999;
    public const string Checkout = "checkout.place_order";
    public const string ChangedTable = "stock";
    public static readonly string[] Extracted = ["stock", "payments"];

    public static readonly Dictionary<string, string> TableOwner = new()
    {
        ["products"] = "catalogue",
        ["reviews"] = "catalogue",
        ["orders"] = "ordering",
        ["order_lines"] = "ordering",
        ["stock"] = "stock",
        ["payments"] = "payments",
        ["customers"] = "accounts",
        ["addresses"] = "accounts",
    };

    public static readonly Piece[] Storefront =
    [
        new("checkout.place_order", "ordering",
            ["orders", "order_lines", "stock", "products", "customers", "addresses", "payments"]),
        new("checkout.cart_check", "ordering", ["stock", "products"]),
        new("checkout.reserve_stock", "stock", ["stock"]),
        new("checkout.charge_card", "payments", ["payments", "orders"]),
        new("catalogue.product_page", "catalogue", ["products", "stock", "reviews"]),
        new("catalogue.search", "catalogue", ["products", "stock"]),
        new("catalogue.post_review", "catalogue", ["reviews", "orders", "customers"]),
        new("emails.order_confirmation", "notifications", ["orders", "order_lines", "customers", "products"]),
        new("emails.back_in_stock", "notifications", ["stock", "customers", "products"]),
        new("admin.adjust_stock", "stock", ["stock"]),
        new("admin.sales_report", "reporting", ["orders", "order_lines", "products", "stock"]),
        new("market.stock_sync", "stock", ["stock", "products"]),
        new("account.change_address", "accounts", ["addresses", "customers"]),
        new("jobs.warehouse_handoff", "shipping", ["orders", "order_lines", "addresses", "stock"]),
    ];

    public static readonly Piece LowStockAlert = new("emails.low_stock_alert", "notifications", ["stock"]);

    static List<Piece> ReadersOf(string table, IEnumerable<Piece> pieces) =>
        pieces.Where(p => p.Tables.Contains(table)).ToList();

    static List<Piece> OwnersInside(string table, IEnumerable<Piece> pieces) =>
        ReadersOf(table, pieces).Where(p => p.Module == TableOwner[table]).ToList();

    static List<string> ModulesCalled(Piece piece) =>
        piece.Tables.Select(t => TableOwner[t]).Where(m => m != piece.Module).Distinct()
            .OrderBy(m => m, StringComparer.Ordinal).ToList();

    static List<(Piece Piece, string Table)> Crossings(IEnumerable<Piece> pieces) =>
        pieces.SelectMany(p => p.Tables.Where(t => TableOwner[t] != p.Module).Select(t => (p, t))).ToList();

    static List<Piece> BehindInterfaces(IEnumerable<Piece> pieces) =>
        pieces.Select(p => p with { Tables = p.Tables.Where(t => TableOwner[t] == p.Module).ToArray() }).ToList();

    static long FailedPer10000(int networkCalls) =>
        (long)Math.Round(10000 * (1 - Math.Pow(ServiceUptime, 1 + networkCalls)));

    static void Report(string title, int toEdit, string editNote, int deploys, string deployNote, int networkCalls)
    {
        Console.WriteLine(title);
        Console.WriteLine($"  pieces to edit for the change          {toEdit,3}   {editNote}");
        Console.WriteLine($"  deploys that must go out together      {deploys,3}   {deployNote}");
        Console.WriteLine($"  network calls in one checkout          {networkCalls,3}");
        Console.WriteLine($"  checkouts that fail per 10,000         {FailedPer10000(networkCalls),3}\n");
    }

    public static void OneAppNoBoundaries(Piece[] pieces)
    {
        var readers = ReadersOf(ChangedTable, pieces);
        var folders = readers.Select(p => p.Folder).Distinct().Count();
        Report("1. today: one app, every piece of code reads any table",
            readers.Count, $"of {pieces.Length}, in {folders} folders", 1, "the whole app", 0);
    }

    public static void OneServicePerTable(Piece[] pieces)
    {
        var readers = ReadersOf(ChangedTable, pieces);
        var checkout = pieces.First(p => p.Name == Checkout);
        Report("2. the weekend prototype: one service per table",
            readers.Count, "the same pieces, now over HTTP", 2, "the stock service and the storefront",
            checkout.Tables.Length);
    }

    public static void ModularMonolith(Piece[] pieces)
    {
        var inside = OwnersInside(ChangedTable, pieces);
        Report("3. modular monolith: one app, five modules that own their tables",
            inside.Count, "all inside the stock module", 1, "the whole app", 0);
    }

    public static void ModularThenExtracted(Piece[] pieces)
    {
        var inside = OwnersInside(ChangedTable, pieces);
        var checkout = pieces.First(p => p.Name == Checkout);
        var calls = ModulesCalled(checkout).Count(m => Extracted.Contains(m));
        Report("4. modular monolith, then stock and payments pulled out as services",
            inside.Count, "all inside the stock service", 1, "the stock service", calls);
    }

    public static void BoundaryCheck(Piece[] pieces)
    {
        Console.WriteLine("The boundary check (runs on every build)");
        var found = Crossings(pieces);
        Console.WriteLine($"  today's code against the new boundaries: {found.Count} reads across a boundary");
        foreach (var module in TableOwner.Values.Distinct().OrderBy(m => m, StringComparer.Ordinal))
        {
            var into = found.Count(c => TableOwner[c.Table] == module);
            Console.WriteLine($"    into {module,-12}{into,3}");
        }
        var moved = BehindInterfaces(pieces);
        Console.WriteLine($"  after moving those reads behind each module's interface: {Crossings(moved).Count}");
        Console.WriteLine($"  a new piece, {LowStockAlert.Name}, reads the stock table directly:");
        foreach (var (piece, table) in Crossings(moved.Append(LowStockAlert)))
        {
            var owner = TableOwner[table];
            Console.WriteLine($"    FAIL  {piece.Name} reads {table}, owned by the {owner} module: call {owner}'s interface");
        }
    }
}
