from fastapi import APIRouter
from pydantic import BaseModel

from app.checkout import saga
from app.db import connect
from app.services import Services

router = APIRouter()


class CheckoutRequest(BaseModel):
    order_id: int
    customer: str
    sku: str
    card: str


@router.post("/checkout")
def checkout(request: CheckoutRequest):
    services = Services()
    with connect() as db:
        result = saga.run(db, services, request.order_id, request.customer, request.sku, request.card)
    return {"result": result, "network_calls": services.calls}


@router.get("/orders/confirmed")
def confirmed():
    with connect() as db:
        return {"count": db.execute("SELECT count(*) FROM orders WHERE status = 'confirmed'").fetchone()[0]}
