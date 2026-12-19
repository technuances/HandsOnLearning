namespace EnterpriseApis.Contracts
{
    /// <summary>
    /// Represents an employee record maintained by the HR system.
    /// </summary>
    public sealed record Employee(
        string EmployeeId,
        string Department,
        string Role,
        string EmploymentStatus);

    /// <summary>
    /// Represents an application-specific access right.
    /// </summary>
    public sealed record Entitlement(
        string Application,
        string AccessLevel);

    /// <summary>
    /// Defines the application entitlements required for
    /// an employee belonging to a department and role.
    /// </summary>
    public sealed record OnboardingPolicy(
        string Department,
        string Role,
        IReadOnlyList<Entitlement> RequiredEntitlements);

    /// <summary>
    /// Represents a request to initiate onboarding for
    /// the employee's missing entitlements.
    /// </summary>
    public sealed record CreateOnboardingRequest(
        string EmployeeId,
        IReadOnlyList<Entitlement> RequestedEntitlements);

    /// <summary>
    /// Represents an onboarding request recorded in the
    /// service management system.
    /// </summary>
    public sealed record OnboardingRequest(
        Guid RequestId,
        string EmployeeId,
        IReadOnlyList<Entitlement> RequestedEntitlements,
        string Status,
        DateTimeOffset CreatedAtUtc);
}