using System.Globalization;

namespace Shop.Storefront;

static class Money
{
    public static string Format(long cents) =>
        "$" + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("D2");
}
