from shop.platform.db import as_module


def product_details(db, sku):
    with as_module(db, "catalogue"):
        name, price_cents = db.execute(
            "SELECT name, price_cents FROM catalogue.products WHERE sku = %s", (sku,)).fetchone()
    return name, price_cents
