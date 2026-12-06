from fastapi import APIRouter

from app.db import connect

router = APIRouter()


@router.get("/outbox")
def outbox():
    # How far the relay has got. Events are no longer pulled by readers: the relay pushes them to the
    # broker (see outbox_relay/relay.py), and each reader has its own queue there.
    with connect() as db:
        saved, published = db.execute(
            "SELECT count(*), count(published_at) FROM outbox").fetchone()
    return {"saved": saved, "published": published}
