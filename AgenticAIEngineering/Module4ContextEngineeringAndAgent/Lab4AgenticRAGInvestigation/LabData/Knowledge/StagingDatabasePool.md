# Checkout database connection pool test configuration

## Staging setup
The staging Checkout Service uses a connection pool limit of five connections for load-test reproducibility. The small capacity intentionally triggers database connection acquisition timeouts during synthetic load.

## Applicability
This configuration is used only for the staging environment. Do not interpret the five-connection limit as the production configuration. Use the production architecture and operational metrics when investigating a production incident.
