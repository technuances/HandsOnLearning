# Payment dependency latency

## Symptoms
PAYMENT_REQUEST_TIMEOUT indicates that a payment authorization did not complete within the configured dependency timeout. An elevated payment dependency latency can contribute to Checkout Service latency even when CheckoutDb is healthy.

## Diagnostic checks
Compare payment authorization duration and timeout rate with checkout request latency over the same time interval. Check database pool utilization and acquisition wait to distinguish the dependency from database connection pressure. Use correlated request traces to identify the slow dependency.

## Investigation guidance
Inspect payment provider health and dependency error responses to distinguish upstream processing delay from local network or integration problems. A timeout does not establish a provider outage. Do not retry or change payment behavior as part of a read-only investigation.
