#!/bin/bash
set -e
export PGDATA=/var/lib/postgresql/data
if [ ! -s "$PGDATA/PG_VERSION" ]; then
  until pg_basebackup -h leader -U replicator -D "$PGDATA" -R -X stream; do sleep 1; done
  chmod 700 "$PGDATA"
  echo "recovery_min_apply_delay = '4s'" >> "$PGDATA/postgresql.auto.conf"
fi
exec postgres
