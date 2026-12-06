CREATE ROLE replicator WITH REPLICATION LOGIN PASSWORD 'local-lab-only';

CREATE TABLE reviews (
    review_id  serial PRIMARY KEY,
    customer   text NOT NULL,
    sku        text NOT NULL,
    body       text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);
