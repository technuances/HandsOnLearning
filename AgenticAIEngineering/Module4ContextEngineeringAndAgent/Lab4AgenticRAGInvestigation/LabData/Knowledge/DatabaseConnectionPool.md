# Database connection pool exhaustion

## Symptoms
The event code DB_CONN_ACQUIRE_TIMEOUT indicates that a request exceeded the configured wait for an available database connection. Other symptoms include rising connection acquisition duration, active connections at the pool maximum and increased request latency.

## Diagnostic checks
Compare active connection counts with configured pool capacity over the incident window. Examine acquisition wait duration and transaction duration. Check whether connections are being occupied by long-running transactions, blocking, connection leaks or increased concurrency. An acquisition timeout alone does not establish pool exhaustion.

## Investigation guidance
Use request traces and database diagnostics to identify operations that retain connections. Do not infer a particular transaction, query or defect from pool utilization alone. Increasing pool size without understanding database capacity can move the bottleneck to the database. Escalate proposed remediation to the responsible engineering team.
