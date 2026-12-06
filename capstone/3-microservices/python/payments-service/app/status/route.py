from fastapi import APIRouter

from app.db import connect

router = APIRouter()


@router.get("/status/{order_id}")
def status(order_id: int):
    with connect() as db:
        row = db.execute("SELECT status FROM payments WHERE order_id = %s", (order_id,)).fetchone()
    return {"status": row[0] if row else "none"}


@router.get("/count/{order_id}")
def count(order_id: int):
    with connect() as db:
        return {"count": db.execute("SELECT count(*) FROM payments WHERE order_id = %s", (order_id,)).fetchone()[0]}
