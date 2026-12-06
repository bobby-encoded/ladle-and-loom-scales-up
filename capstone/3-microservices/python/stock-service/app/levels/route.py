from fastapi import APIRouter

from app.db import connect

router = APIRouter()


@router.get("/levels")
def levels():
    with connect() as db:
        rows = db.execute("SELECT sku, qty FROM stock ORDER BY sku").fetchall()
    return {"levels": ", ".join(f"{sku} {qty}" for sku, qty in rows)}
