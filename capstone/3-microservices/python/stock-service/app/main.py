"""The stock service. It owns stock and reservations, and nothing else.

  app/<feature>/route.py     one folder per feature (a vertical slice): the route, its rules, its SQL
  app/db.py                  the connection to this service's own database

Run it alone:  uv run uvicorn app.main:app --port 55451
"""
from fastapi import FastAPI

from app.admin.route import router as admin
from app.levels.route import router as levels
from app.release.route import router as release
from app.reserve.route import router as reserve

app = FastAPI(title="stock")
for router in (reserve, release, levels, admin):
    app.include_router(router)


@app.get("/health")
def health():
    # Answers for this process only. It does not query the database (chapter 28).
    return {"status": "ok"}
