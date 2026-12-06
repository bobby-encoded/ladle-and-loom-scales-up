from shop.platform.db import as_module
from shop.stock.storage import layout


def reserve(db, sku, region="na"):
    # One statement reads and writes the count, and refuses to go below zero (chapter 7).
    with as_module(db, "stock"):
        if layout["per_region"]:
            row = db.execute("UPDATE stock.stock SET qty = qty - 1 WHERE sku = %s AND region = %s AND qty >= 1"
                             " RETURNING sku", (sku, region)).fetchone()
        else:
            row = db.execute("UPDATE stock.stock SET qty = qty - 1 WHERE sku = %s AND qty >= 1 RETURNING sku",
                             (sku,)).fetchone()
    return row is not None
