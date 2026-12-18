-- One database per service. Runs once, when the postgres volume is first created.
CREATE DATABASE printflow_identity;
CREATE DATABASE printflow_catalog;
CREATE DATABASE printflow_orders;
CREATE DATABASE printflow_documents;
CREATE DATABASE printflow_notifications;
