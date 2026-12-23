# Checkout Service architecture

## Request path
The Checkout Service validates a basket, persists the order in CheckoutDb and calls PaymentGateway for payment authorization. Each upstream dependency has an independent timeout and latency metric. A slow dependency can increase end-to-end checkout latency without a corresponding rise in application CPU.

## Database connection management
CheckoutDb connections are acquired from an application-level connection pool. Production has a configured maximum of 50 connections per application instance. A request can wait when the pool is saturated. Each transaction should release its connection when it completes.

## Operational signals
Correlate checkout request duration with database connection acquisition duration, active pool connections, transaction duration and payment authorization duration over the same incident interval. Dependency-specific trace events help distinguish database waiting from payment processing delays.
