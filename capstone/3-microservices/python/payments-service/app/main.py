"""The payments service. It owns payments, and publishes what happened to them from an outbox.

  app/<feature>/route.py     one folder per feature (a vertical slice)
  app/db.py                  the connection to this service's own database

Run it alone:  uv run uvicorn app.main:app --port 55452
"""
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

from app.admin import route as admin
from app.authorize.route import router as authorize
from app.capture.route import router as capture
from app.events.route import router as events
from app.outbox_relay import relay
from app.status.route import router as status



@asynccontextmanager
async def lifespan(app):
    # The relay runs for as long as the service does. It is started only when a broker address is
    # configured, so the service's own tests run without one.
    relay.start()
    yield


app = FastAPI(title="payments", lifespan=lifespan)
for router in (authorize, capture, status, events, admin.router):
    app.include_router(router)


@app.middleware("http")
async def refuse_while_down(request: Request, call_next):
    # A switch for the demo, so the day can include "payments is unreachable". See admin/route.py.
    if admin.state["down"] and not request.url.path.startswith("/admin"):
        return JSONResponse({"error": "unavailable"}, status_code=503)
    return await call_next(request)


@app.get("/health")
def health():
    return {"status": "ok"}
