from dataclasses import dataclass

SERVICE_UPTIME = 0.999
CHECKOUT = "checkout.place_order"
CHANGED_TABLE = "stock"
EXTRACTED = ("stock", "payments")

TABLE_OWNER = {
    "products": "catalogue",
    "reviews": "catalogue",
    "orders": "ordering",
    "order_lines": "ordering",
    "stock": "stock",
    "payments": "payments",
    "customers": "accounts",
    "addresses": "accounts",
}


@dataclass(frozen=True)
class Piece:
    name: str
    module: str
    tables: tuple

    @property
    def folder(self):
        return self.name.split(".")[0]


STOREFRONT = [
    Piece("checkout.place_order", "ordering",
          ("orders", "order_lines", "stock", "products", "customers", "addresses", "payments")),
    Piece("checkout.cart_check", "ordering", ("stock", "products")),
    Piece("checkout.reserve_stock", "stock", ("stock",)),
    Piece("checkout.charge_card", "payments", ("payments", "orders")),
    Piece("catalogue.product_page", "catalogue", ("products", "stock", "reviews")),
    Piece("catalogue.search", "catalogue", ("products", "stock")),
    Piece("catalogue.post_review", "catalogue", ("reviews", "orders", "customers")),
    Piece("emails.order_confirmation", "notifications", ("orders", "order_lines", "customers", "products")),
    Piece("emails.back_in_stock", "notifications", ("stock", "customers", "products")),
    Piece("admin.adjust_stock", "stock", ("stock",)),
    Piece("admin.sales_report", "reporting", ("orders", "order_lines", "products", "stock")),
    Piece("market.stock_sync", "stock", ("stock", "products")),
    Piece("account.change_address", "accounts", ("addresses", "customers")),
    Piece("jobs.warehouse_handoff", "shipping", ("orders", "order_lines", "addresses", "stock")),
]

LOW_STOCK_ALERT = Piece("emails.low_stock_alert", "notifications", ("stock",))


def readers_of(table, pieces):
    return [p for p in pieces if table in p.tables]


def owners_inside(table, pieces):
    return [p for p in readers_of(table, pieces) if p.module == TABLE_OWNER[table]]


def modules_called(piece):
    return sorted({TABLE_OWNER[t] for t in piece.tables} - {piece.module})


def crossings(pieces):
    return [(p, t) for p in pieces for t in p.tables if TABLE_OWNER[t] != p.module]


def behind_interfaces(pieces):
    return [Piece(p.name, p.module, tuple(t for t in p.tables if TABLE_OWNER[t] == p.module)) for p in pieces]


def failed_per_10000(network_calls):
    return round(10000 * (1 - SERVICE_UPTIME ** (1 + network_calls)))


def report(title, to_edit, edit_note, deploys, deploy_note, network_calls):
    print(title)
    print(f"  pieces to edit for the change          {to_edit:>3}   {edit_note}")
    print(f"  deploys that must go out together      {deploys:>3}   {deploy_note}")
    print(f"  network calls in one checkout          {network_calls:>3}")
    print(f"  checkouts that fail per 10,000         {failed_per_10000(network_calls):>3}\n")


def one_app_no_boundaries(pieces):
    readers = readers_of(CHANGED_TABLE, pieces)
    folders = {p.folder for p in readers}
    report("1. today: one app, every piece of code reads any table",
           len(readers), f"of {len(pieces)}, in {len(folders)} folders", 1, "the whole app", 0)


def one_service_per_table(pieces):
    readers = readers_of(CHANGED_TABLE, pieces)
    checkout = next(p for p in pieces if p.name == CHECKOUT)
    report("2. the weekend prototype: one service per table",
           len(readers), "the same pieces, now over HTTP", 2, "the stock service and the storefront",
           len(checkout.tables))


def modular_monolith(pieces):
    inside = owners_inside(CHANGED_TABLE, pieces)
    report("3. modular monolith: one app, five modules that own their tables",
           len(inside), "all inside the stock module", 1, "the whole app", 0)


def modular_then_extracted(pieces):
    inside = owners_inside(CHANGED_TABLE, pieces)
    checkout = next(p for p in pieces if p.name == CHECKOUT)
    calls = [m for m in modules_called(checkout) if m in EXTRACTED]
    report("4. modular monolith, then stock and payments pulled out as services",
           len(inside), "all inside the stock service", 1, "the stock service", len(calls))


def boundary_check(pieces):
    print("The boundary check (runs on every build)")
    found = crossings(pieces)
    print(f"  today's code against the new boundaries: {len(found)} reads across a boundary")
    for module in sorted(set(TABLE_OWNER.values())):
        into = sum(1 for _, table in found if TABLE_OWNER[table] == module)
        print(f"    into {module:<12}{into:>3}")
    moved = behind_interfaces(pieces)
    print(f"  after moving those reads behind each module's interface: {len(crossings(moved))}")
    print(f"  a new piece, {LOW_STOCK_ALERT.name}, reads the stock table directly:")
    for piece, table in crossings(moved + [LOW_STOCK_ALERT]):
        owner = TABLE_OWNER[table]
        print(f"    FAIL  {piece.name} reads {table}, owned by the {owner} module: call {owner}'s interface")


if __name__ == "__main__":
    print(f"Ladle & Loom storefront: {len(STOREFRONT)} pieces of code, {len(TABLE_OWNER)} tables,"
          f" each service up {SERVICE_UPTIME * 100:.1f}% of the time")
    print("The change: stock is counted per region, so the stock table's shape changes\n")
    one_app_no_boundaries(STOREFRONT)
    one_service_per_table(STOREFRONT)
    modular_monolith(STOREFRONT)
    modular_then_extracted(STOREFRONT)
    boundary_check(STOREFRONT)
