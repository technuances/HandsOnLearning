# Long-running database transactions

## Failure mechanism
Transactions that take longer than normal can occupy pooled connections for extended intervals. During concurrent requests, this can reduce available connections and increase acquisition wait times.

## Diagnostic checks
Compare transaction duration percentiles and counts of long-running transactions with normal operating values. Examine blocking, query execution plans, recent workload changes and request traces where available. A long-running transaction does not by itself prove a deadlock or connection leak.

## Interpreting results
An increase in transaction duration together with high pool utilization and acquisition timeouts supports an investigation into connection retention. Establish the mechanism and affected database operations before declaring the underlying root cause.
