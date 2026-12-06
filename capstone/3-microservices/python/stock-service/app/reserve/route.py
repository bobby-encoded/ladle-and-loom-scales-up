from fastapi import APIRouter
from fastapi.responses import JSONResponse
from pydantic import BaseModel

from app.db import connect

router = APIRouter()


class ReserveRequest(BaseModel):
    order_id: int
    sku: str


@router.post("/reserve")
def reserve(request: ReserveRequest):
    # The order ID is the idempotency key. If the storefront didn't hear our answer and asks again,
    # the second request finds the reservation already made and takes nothing more (chapter 16).
    # Other scenario: without this, a retried reserve takes two throws for one order.
    with connect() as db, db.transaction():
        if db.execute("SELECT 1 FROM reservations WHERE order_id = %s", (request.order_id,)).fetchone():
            return {"reserved": True}
        taken = db.execute(
            "UPDATE stock SET qty = qty - 1 WHERE sku = %s AND qty >= 1 RETURNING sku", (request.sku,)).fetchone()
        if taken is None:
            return JSONResponse({"reserved": False}, status_code=409)
        db.execute("INSERT INTO reservations VALUES (%s, %s, 'held')", (request.order_id, request.sku))
        return {"reserved": True}
