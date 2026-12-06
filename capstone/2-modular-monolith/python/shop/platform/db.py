"""The few things every module shares: how to connect, and how to act as a module.

Keep this folder tiny. Anything that lands here is shared by every module, so every module depends on it,
and a "common" folder that grows is how a modular monolith turns back into a tangle.
"""
from contextlib import contextmanager
from pathlib import Path

import psycopg

DATABASE = "postgresql://loom:local-lab-only@localhost:55440/modular"


def connect():
    return psycopg.connect(DATABASE, autocommit=True)


def reset(db):
    db.execute((Path(__file__).parent / "schema.sql").read_text())


def money(cents):
    return f"${cents // 100:,}.{cents % 100:02d}"


@contextmanager
def as_module(db, module):
    # Everything inside this block runs with that module's database rights and no others.
    # Other scenario: without roles the boundary is only a convention, and conventions last until the
    # next deadline. The import check in tests/test_boundaries.py and the roles in the database catch
    # different mistakes, and it is worth having both.
    db.execute(f"SET ROLE {module}_module")
    try:
        yield
    finally:
        # After an error the transaction is aborted and refuses every statement until it ends. The
        # database puts the role back itself when it rolls the transaction back.
        if db.info.transaction_status != psycopg.pq.TransactionStatus.INERROR:
            db.execute("RESET ROLE")
