-- Run in psql as PostgreSQL administrator; replace the example password.
-- Run once, outside a transaction. Existing roles/databases are never dropped.
CREATE ROLE task_app LOGIN PASSWORD 'abc';
CREATE DATABASE task_allocation OWNER task_app ENCODING 'UTF8';
