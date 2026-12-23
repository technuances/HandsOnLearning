# Historical incident: checkout database connection saturation

## Incident summary
On 14 July 2026, Checkout Service latency increased while database connection acquisition timeouts were observed.

## Confirmed historical cause
During that investigation, database diagnostics and correlated traces identified that a long-running order reconciliation transaction retained connections across concurrent requests. The pool reached its configured capacity and other requests waited for connections.

## Lessons
Inspect transaction duration and connection acquisition metrics when similar symptoms recur. The historical outcome is a diagnostic hypothesis for later incidents, not evidence that the same transaction or cause is present in a new incident.
