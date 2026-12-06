from fastapi import APIRouter

from app.db import connect

router = APIRouter()

SCHEMA = """
DROP TABLE IF EXISTS reservations, stock;
CREATE TABLE stock        (sku text PRIMARY KEY, qty int NOT NULL CHECK (qty >= 0));
CREATE TABLE reservations (order_id int PRIMARY KEY, sku text NOT NULL, status text NOT NULL);
INSERT INTO stock VALUES ('LL-POUR-SET', 3), ('LL-LINEN-THROW', 1), ('LL-OAK-LADLE', 5);
"""


@router.post("/admin/reset")
def reset():
    # For the demo only: put the tables back to the start of the day. The service owns its own schema,
    # so it is the service that creates it. A real service would run versioned migrations at deploy time.
    with connect() as db:
        db.execute(SCHEMA)
    return {"reset": True}
