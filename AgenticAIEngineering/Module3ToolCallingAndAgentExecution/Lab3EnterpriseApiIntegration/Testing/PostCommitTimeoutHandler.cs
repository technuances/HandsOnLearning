// Design note:
// The purpose of this component is to simulate a timeout after the upstream service has successfully processed a POST request.
// We will introduce the fault at the HTTP client boundary using a DelegatingHandler.
// This avoids introducing artificial failure behaviour into our enterprise service.
// The actual POST request reaches EnterpriseApis. We simulate the failure only after receiving a successful response.
// This allows us to test the distinction between an unsuccessful HTTP interaction and an unsuccessful business operation.

namespace OnboardingAgent.Testing
{
    /// <summary>
    /// Simulates losing the HTTP response after a successful
    /// state-changing operation. Optionally prevents reconciliation.
    /// Used exclusively for testing.
    /// </summary>
    public sealed class PostCommitTimeoutHandler : DelegatingHandler
    {
        private readonly bool _failReconciliation;
        private int _injected;

        public bool TimeoutInjected =>
            Volatile.Read(ref _injected) == 1;

        public PostCommitTimeoutHandler(
            bool failReconciliation = false)
            : base(new HttpClientHandler())
        {
            _failReconciliation = failReconciliation;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            // Simulate an unavailable operation lookup endpoint.
            if (_failReconciliation &&
                request.Method == HttpMethod.Get &&
                request.RequestUri!.AbsolutePath.Contains(
                    "/by-operation/",
                    StringComparison.Ordinal))
            {
                throw new HttpRequestException(
                    "Simulated reconciliation failure.");
            }

            HttpResponseMessage response =
                await base.SendAsync(
                    request, cancellationToken);

            if (request.Method == HttpMethod.Post &&
                request.RequestUri!.AbsolutePath ==
                    "/api/service-management/onboarding-requests" &&
                response.IsSuccessStatusCode &&
                Interlocked.Exchange(ref _injected, 1) == 0)
            {
                // The enterprise service has processed the request.
                // Suppress its response until HttpClient times out.
                using (response)
                {
                    await Task.Delay(
                        Timeout.InfiniteTimeSpan,
                        cancellationToken);

                    throw new InvalidOperationException(
                        "Expected HTTP request timeout.");
                }
            }

            return response;
        }
    }
}