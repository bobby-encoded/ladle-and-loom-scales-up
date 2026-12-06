using Npgsql;
using Shop.Platform;

namespace Shop.Ordering.OldCartCheck;

static class ReadStockDirectly
{
    // What the cart did in chapter 12: read the stock table directly, from ordering code. It is kept
    // here on purpose, to show the database refusing it.
    public static async Task<string> Run(Db db, string sku)
    {
        await using var transaction = await db.Connection.BeginTransactionAsync();
        try
        {
            await db.Run("SET LOCAL ROLE ordering_module");
            await db.Scalar("SELECT qty FROM stock.stock WHERE sku = $1", sku);
            await transaction.CommitAsync();
            return "allowed";
        }
        catch (PostgresException refused) when (refused.SqlState == "42501")
        {
            await transaction.RollbackAsync();
            return $"refused by the database ({refused.SqlState})";
        }
    }
}
