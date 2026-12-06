from fastapi import APIRouter
from fastapi.responses import JSONResponse
from pydantic import BaseModel

from app.db import connect

router = APIRouter()
DECLINED_CARD = "4000-0002"


class AuthorizeRequest(BaseModel):
    key: str
    order_id: int
    card: str
    amount_cents: int


@router.post("/authorize")
def authorize(request: AuthorizeRequest):
    # An authorization is a hold on the card, not a charge. It can be dropped without the customer ever
    # seeing anything on a statement, which is why the saga takes it before confirming the order and
    # only captures (takes the money) at the very end.
    if request.card == DECLINED_CARD:
        return JSONResponse({"authorized": False}, status_code=402)
    # The unique key makes a repeat harmless: the second insert changes nothing (chapter 16).
    with connect() as db:
        db.execute("INSERT INTO payments VALUES (%s, %s, %s, 'authorized', 1) ON CONFLICT (idempotency_key) DO NOTHING",
                   (request.key, request.order_id, request.amount_cents))
    return {"authorized": True}
