import psycopg

from shop.platform.db import as_module


def cart_check_the_old_way(db, sku):
    # What the cart did in chapter 12: read the stock table directly, from ordering code. It is kept
    # here on purpose, to show the database refusing it.
    try:
        with db.transaction(), as_module(db, "ordering"):
            db.execute("SELECT qty FROM stock.stock WHERE sku = %s", (sku,))
        return "allowed"
    except psycopg.errors.InsufficientPrivilege as refused:
        return f"refused by the database ({refused.sqlstate})"
