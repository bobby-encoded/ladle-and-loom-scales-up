from shop.platform.db import as_module


def levels(db):
    with as_module(db, "stock"):
        rows = db.execute("SELECT sku, sum(qty) FROM stock.stock GROUP BY sku ORDER BY sku").fetchall()
    return ", ".join(f"{sku} {qty}" for sku, qty in rows)
