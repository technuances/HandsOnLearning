using EnterpriseApis.Contracts;
using EnterpriseApis.Data;

// This component represents the state-changing capability within the service management system.
// It enforces business rules and prevents duplicate onboarding requests.

// Important design decisions:
//There are three distinct concerns implemented here.
//Concern	                            Behaviour
//Business validation	                Independently verifies the employee, applicable policy and requested entitlements.
//Idempotency	                        Repeating an operation with the same operation ID and input returns the existing request.
//Business-level duplicate prevention	Prevents another pending request from being created for the same employee, even when a different operation ID is supplied.
namespace EnterpriseApis.Services
{
    /// <summary>
    /// Represents the outcome of an onboarding request operation.
    /// </summary>
    public enum CreateRequestOutcome
    {
        Created,
        Existing,
        Invalid,
        NotFound,
        Conflict
    }

    /// <summary>
    /// Represents the result of attempting to create
    /// an onboarding request.
    /// </summary>
    public sealed record CreateRequestResult(
        CreateRequestOutcome Outcome,
        OnboardingRequest? Request = null,
        string? Error = null);

    /// <summary>
    /// Validates onboarding requests against enterprise policies
    /// and maintains request state and idempotency mappings.
    /// </summary>
    public sealed class OnboardingRequestService
    {
        private readonly EnterpriseData _data;

        private readonly Dictionary<Guid, OnboardingRequest>
            _requests = [];

        private readonly Dictionary<Guid, OnboardingRequest>
            _operations = [];

        private readonly object _gate = new();

        public OnboardingRequestService(EnterpriseData data)
        {
            _data = data;
        }

        public CreateRequestResult Create(
            Guid operationId,
            CreateOnboardingRequest input)
        {
            if (string.IsNullOrWhiteSpace(input.EmployeeId) ||
                input.RequestedEntitlements is null ||
                input.RequestedEntitlements.Count == 0 ||
                input.RequestedEntitlements.Any(
                    entitlement =>
                        entitlement is null ||
                        string.IsNullOrWhiteSpace(entitlement.Application) ||
                        string.IsNullOrWhiteSpace(entitlement.AccessLevel)))
            {
                return new(
                    CreateRequestOutcome.Invalid,
                    Error: "Invalid onboarding request.");
            }

            var requested = input.RequestedEntitlements.ToHashSet();

            if (requested.Count != input.RequestedEntitlements.Count)
            {
                return new(
                    CreateRequestOutcome.Invalid,
                    Error: "Duplicate entitlements are not permitted.");
            }

            // Protect the check-and-create sequence against
            // concurrent requests within this service instance.
            lock (_gate)
            {
                // The operation ID identifies a logical operation,
                // rather than an individual HTTP invocation.
                if (_operations.TryGetValue(
                    operationId, out var previous))
                {
                    if (previous.EmployeeId == input.EmployeeId &&
                        requested.SetEquals(previous.RequestedEntitlements))
                    {
                        return new(
                            CreateRequestOutcome.Existing,
                            previous);
                    }

                    return new(
                        CreateRequestOutcome.Conflict,
                        Error: "Operation ID was reused with different input.");
                }

                var employee = _data.GetEmployee(input.EmployeeId);

                if (employee is null)
                {
                    return new(
                        CreateRequestOutcome.NotFound,
                        Error: "Employee not found.");
                }

                if (employee.EmploymentStatus != "Active")
                {
                    return new(
                        CreateRequestOutcome.Invalid,
                        Error: "Employee is not active.");
                }

                var policy = _data.GetPolicy(
                    employee.Department,
                    employee.Role);

                if (policy is null)
                {
                    return new(
                        CreateRequestOutcome.Invalid,
                        Error: "No applicable onboarding policy exists.");
                }

                var existingEntitlements =
                    _data.GetEntitlements(employee.EmployeeId);

                var missingEntitlements =
                    policy.RequiredEntitlements
                        .Except(existingEntitlements)
                        .ToArray();

                // The enterprise service independently determines
                // the required access. It does not trust the caller's
                // entitlement recommendations.
                if (!requested.SetEquals(missingEntitlements))
                {
                    return new(
                        CreateRequestOutcome.Invalid,
                        Error: "Requested entitlements do not match " +
                               "the employee's missing required entitlements.");
                }

                // Business-level duplicate prevention, independent
                // of transport-level idempotency.
                var pendingRequest = _requests.Values.FirstOrDefault(
                    request =>
                        request.EmployeeId == employee.EmployeeId &&
                        request.Status == "PendingApproval");

                if (pendingRequest is not null)
                {
                    if (!requested.SetEquals(
                        pendingRequest.RequestedEntitlements))
                    {
                        return new(
                            CreateRequestOutcome.Conflict,
                            Error: "A different onboarding request is pending.");
                    }

                    _operations.Add(operationId, pendingRequest);

                    return new(
                        CreateRequestOutcome.Existing,
                        pendingRequest);
                }

                var onboardingRequest = new OnboardingRequest(
                    Guid.NewGuid(),
                    employee.EmployeeId,
                    missingEntitlements,
                    "PendingApproval",
                    DateTimeOffset.UtcNow);

                _requests.Add(
                    onboardingRequest.RequestId,
                    onboardingRequest);

                _operations.Add(
                    operationId,
                    onboardingRequest);

                return new(
                    CreateRequestOutcome.Created,
                    onboardingRequest);
            }
        }

        public OnboardingRequest? GetRequest(Guid requestId)
        {
            lock (_gate)
            {
                return _requests.GetValueOrDefault(requestId);
            }
        }

        public OnboardingRequest? GetByOperation(Guid operationId)
        {
            lock (_gate)
            {
                return _operations.GetValueOrDefault(operationId);
            }
        }
    }
}