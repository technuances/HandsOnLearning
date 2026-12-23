# Historical incident: slow payment authorizations

## Incident summary
On 22 September 2026, checkout requests were slow and payment authorization timeouts increased. CheckoutDb connection pool utilization remained below capacity.

## Confirmed historical cause
The payment operations team confirmed an upstream payment authorization service degradation after examining provider-side traces.

## Lessons
Compare the latency and error rate of individual upstream dependencies before choosing a diagnostic path. Similar checkout symptoms can arise from different failure mechanisms. Historical provider degradation does not establish a current outage.
