from fastapi import APIRouter

from app.db import connect
from app.services import Services

router = APIRouter()


def money(cents):
    return f"${cents // 100:,}.{cents % 100:02d}"


@router.get("/orders/{order_id}/page")
def order_page(order_id: int):
    # One thing, by its ID: ask the service that owns each piece (API composition, chapter 14). If
    # payments doesn't answer, the page still shows the order.
    with connect() as db:
        customer, name, total, order_status = db.execute(
            "SELECT o.customer, p.name, o.total_cents, o.status FROM orders o JOIN products p USING (sku)"
            " WHERE o.order_id = %s", (order_id,)).fetchone()
    status, payload = Services().payments(f"/status/{order_id}")
    payment = payload["status"] if status == 200 else "status unavailable right now"
    return {"page": f"order {order_id}: {customer}, {name}, {money(total)}, order {order_status}, payment {payment}"}
