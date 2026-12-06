from fastapi import APIRouter

from app.db import connect
from app.order_page.route import money
from app.payment_events import consumer
from app.sales_report import read_model

router = APIRouter()


@router.get("/read-model")
def read_model_status():
    # How far the read model has got, and how many messages this service has had to set aside.
    with connect() as db:
        position = read_model.position(db)
    return {"position": position, "dead_lettered": consumer.dead_letter_count() if consumer.BROKER_URL else 0}


@router.get("/reports/sales")
def sales_report():
    # A question across many rows: answered from the read model, with no calls to anyone. It works
    # while payments is down, and it is only as fresh as the last event the consumer applied.
    with connect() as db:
        count, total = read_model.totals(db)
    return {"report": f"{count} orders paid, {money(total)}"}
