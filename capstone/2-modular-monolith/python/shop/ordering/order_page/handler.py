from shop.catalogue import api as catalogue
from shop.payments import api as payments
from shop.platform.db import as_module, money


def order_page(db, order_id):
    # No JOIN across modules any more. Three function calls, stitched together here. They are ordinary
    # in-process calls, so this costs almost nothing. In build 3 the same three become network calls.
    with as_module(db, "ordering"):
        customer, sku, total, status = db.execute(
            "SELECT customer, sku, total_cents, status FROM ordering.orders WHERE order_id = %s", (order_id,)).fetchone()
    name, _ = catalogue.product_details(db, sku)
    return (f"order {order_id}: {customer}, {name}, {money(total)}, order {status},"
            f" payment {payments.status_of(db, order_id)}")
