from fastapi import APIRouter
from pydantic import BaseModel

from app.db import connect

router = APIRouter()


class CaptureRequest(BaseModel):
    key: str


@router.post("/capture")
def capture(request: CaptureRequest):
    # The outbox (chapter 18): the payment row and the event about it are saved in ONE transaction, so
    # there is never a captured payment that nobody was told about.
    # Other scenario: "update the row, then publish to a broker" loses the event if the process dies
    # between the two lines.
    # The event is not sent from here. A relay publishes it to the broker afterwards.
    with connect() as db, db.transaction():
        row = db.execute("UPDATE payments SET status = 'captured', version = version + 1"
                         " WHERE idempotency_key = %s AND status = 'authorized'"
                         " RETURNING order_id, amount_cents, version", (request.key,)).fetchone()
        if row:
            db.execute("INSERT INTO outbox (order_id, status, amount_cents, version) VALUES (%s, 'captured', %s, %s)", row)
    return {"captured": True}
