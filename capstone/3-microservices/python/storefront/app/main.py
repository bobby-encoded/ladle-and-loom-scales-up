"""The storefront. It owns orders, the catalogue, the saga log and the read models.

  app/checkout/        the saga: the steps of a checkout, their undo, and the log
  app/order_page/      one order, stitched together from the services that own the pieces
  app/payment_events/  this service's queue on the broker: payment events in, read model updated
  app/sales_report/    the read model, and the report that reads it
  app/services.py      the only file that knows where the other services are

Run it alone:  uv run uvicorn app.main:app --port 55450
"""
from contextlib import asynccontextmanager

from fastapi import FastAPI

from app.admin.route import router as admin
from app.checkout.route import router as checkout
from app.order_page.route import router as order_page
from app.payment_events import consumer
from app.sales_report.route import router as sales_report



@asynccontextmanager
async def lifespan(app):
    # The consumer runs for as long as the service does. It is started only when a broker address is
    # configured, so the service's own tests run without one.
    consumer.start()
    yield


app = FastAPI(title="storefront", lifespan=lifespan)
for router in (checkout, order_page, sales_report, admin):
    app.include_router(router)


@app.get("/health")
def health():
    return {"status": "ok"}
