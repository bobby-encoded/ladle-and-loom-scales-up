"""This service's own database. No other service connects to it.

Each service has a file like this one. They look alike, and they are deliberately not shared: a shared
library between services is a way for one service's change to break another.
"""
import os

import psycopg

DATABASE_URL = os.environ.get("DATABASE_URL", "postgresql://loom:local-lab-only@localhost:55440/payments_db")


def connect():
    return psycopg.connect(DATABASE_URL, autocommit=True)
