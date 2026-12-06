"""The checkout slice. Everything this one feature needs lives in this folder: the steps, and its SQL.

That is what "vertical slice" means. The alternative, layers (a controllers folder, a services folder, a
repositories folder), spreads one feature across three places, so one change touches three folders. Here
a change to checkout is a change to this folder.
"""
from shop.catalogue import api as catalogue
from shop.payments import api as payments
from shop.platform.db import as_module
from shop.stock import api as stock


def checkout(db, order_id, customer, sku, card):
    # Still ONE transaction, across four modules. That is the big advantage of this build over build 3:
    # the modules are separated by rules, and the database can still undo everything together.
    try:
        with db.transaction():
            if not stock.reserve(db, sku):
                raise LookupError("sold out")
            _, price = catalogue.product_details(db, sku)
            with as_module(db, "ordering"):
                db.execute("INSERT INTO ordering.orders VALUES (%s, %s, %s, %s, 'confirmed')",
                           (order_id, customer, sku, price))
            if not payments.charge(db, order_id, card, price):
                raise PermissionError("card declined")
        return "confirmed"
    except LookupError:
        return "sold out, not charged"
    except PermissionError:
        return "card declined, nothing reserved"


def confirmed_count(db):
    with as_module(db, "ordering"):
        return db.execute("SELECT count(*) FROM ordering.orders WHERE status = 'confirmed'").fetchone()[0]
