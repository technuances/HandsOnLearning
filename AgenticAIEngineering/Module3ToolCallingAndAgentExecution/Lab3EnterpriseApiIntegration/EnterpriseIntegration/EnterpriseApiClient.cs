using System.Net.Http.Json;
using System.Text.Json;

namespace OnboardingAgent.EnterpriseIntegration
{
    /// <summary>
    /// Represents the HTTP status and response body
    /// returned by an upstream enterprise API.
    /// </summary>
    public sealed record EnterpriseApiResponse(
        int StatusCode,
        JsonElement Body);

    /// <summary>
    /// Represents an application entitlement requested
    /// during employee onboarding.
    /// </summary>
    public sealed record RequestedEntitlement(
        string Application,
        string AccessLevel);

    /// <summary>
    /// This class encapsulates the enterprise HTTP API contracts, without having any knowledge of models or agents.
    /// Provides access to HR, Identity and Service
    /// Management operations exposed by EnterpriseApis.
    /// </summary>
    public sealed class EnterpriseApiClient
    {
        private readonly HttpClient _httpClient;

        public EnterpriseApiClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public Task<EnterpriseApiResponse> GetEmployeeAsync(
            string employeeId,
            CancellationToken cancellationToken = default)
        {
            return GetAsync(
                $"api/hr/employees/{Uri.EscapeDataString(employeeId)}",
                cancellationToken);
        }

        public Task<EnterpriseApiResponse> GetOnboardingPolicyAsync(
            string department,
            string role,
            CancellationToken cancellationToken = default)
        {
            string path =
                "api/hr/onboarding-policies" +
                $"?department={Uri.EscapeDataString(department)}" +
                $"&role={Uri.EscapeDataString(role)}";

            return GetAsync(path, cancellationToken);
        }

        public Task<EnterpriseApiResponse> GetEntitlementsAsync(
            string employeeId,
            CancellationToken cancellationToken = default)
        {
            return GetAsync(
                $"api/identity/employees/" +
                $"{Uri.EscapeDataString(employeeId)}/entitlements",
                cancellationToken);
        }

        public Task<EnterpriseApiResponse> CreateOnboardingRequestAsync(
            Guid operationId,
            string employeeId,
            IReadOnlyList<RequestedEntitlement> entitlements,
            CancellationToken cancellationToken = default)
        {
            var request = new HttpRequestMessage(
                HttpMethod.Post,
                "api/service-management/onboarding-requests");

            // The operation identifier must remain stable
            // across retries of the same logical operation.
            request.Headers.Add(
                "Idempotency-Key",
                operationId.ToString());

            request.Content = JsonContent.Create(new
            {
                employeeId,
                requestedEntitlements = entitlements
            });

            return SendAsync(request, cancellationToken);
        }

        public Task<EnterpriseApiResponse> GetByOperationAsync(
            Guid operationId,
            CancellationToken cancellationToken = default)
        {
            return GetAsync(
                $"api/service-management/onboarding-requests/" +
                $"by-operation/{operationId}",
                cancellationToken);
        }

        private Task<EnterpriseApiResponse> GetAsync(
            string path,
            CancellationToken cancellationToken)
        {
            return SendAsync(
                new HttpRequestMessage(HttpMethod.Get, path),
                cancellationToken);
        }

        private async Task<EnterpriseApiResponse> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            using (request)
            {
                using HttpResponseMessage response =
                    await _httpClient.SendAsync(
                        request, cancellationToken);

                // Preserve HTTP business errors such as 404
                // and 409 instead of throwing for every
                // non-success status code.
                string body = await response.Content.ReadAsStringAsync(cancellationToken);

                // Non-success HTTP responses may not contain a response body.
                // Preserve the status code without attempting to parse empty JSON.
                if (!response.IsSuccessStatusCode &&
                    string.IsNullOrWhiteSpace(body))
                {
                    return new EnterpriseApiResponse(
                        (int)response.StatusCode,
                        JsonSerializer.SerializeToElement<object?>(null));
                }

                using var document = JsonDocument.Parse(body);

                return new EnterpriseApiResponse(
                    (int)response.StatusCode,
                    document.RootElement.Clone());
            }
        }
    }
}