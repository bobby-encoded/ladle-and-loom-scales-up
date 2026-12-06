from fastapi import APIRouter
from pydantic import BaseModel

from app.db import connect

router = APIRouter()


class ReleaseRequest(BaseModel):
    order_id: int


@router.post("/release")
def release(request: ReleaseRequest):
    # The undo for reserve. It must be safe to call twice, and safe to call when nothing was reserved,
    # because a saga's recovery may call it without knowing how far things got.
    with connect() as db, db.transaction():
        row = db.execute("UPDATE reservations SET status = 'released' WHERE order_id = %s AND status = 'held'"
                         " RETURNING sku", (request.order_id,)).fetchone()
        if row:
            db.execute("UPDATE stock SET qty = qty + 1 WHERE sku = %s", (row[0],))
    return {"released": row is not None}
