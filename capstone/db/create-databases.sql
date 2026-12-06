-- One Postgres server stands in for several here, to keep the laptop setup small.
-- Build 1 uses one database. Build 2 uses one database with a schema and a role per module.
-- Build 3 uses three databases, one per service. In a real system those would be three servers:
-- the point of the split is that one can be down, slow or resized without the others noticing.
CREATE DATABASE simple;
CREATE DATABASE modular;
CREATE DATABASE orders_db;
CREATE DATABASE stock_db;
CREATE DATABASE payments_db;

-- Build 2: one role per module. The app logs in as "loom" and switches to a module's role
-- before running that module's SQL, so the database itself refuses a query that crosses a boundary.
CREATE ROLE catalogue_module;
CREATE ROLE ordering_module;
CREATE ROLE stock_module;
CREATE ROLE payments_module;
CREATE ROLE reporting_module;
