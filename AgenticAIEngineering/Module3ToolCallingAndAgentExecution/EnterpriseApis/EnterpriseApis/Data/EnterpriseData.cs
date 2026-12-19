using EnterpriseApis.Contracts;

namespace EnterpriseApis.Data
{
    /// <summary>
    /// Represents simulated HR, onboarding policy and identity
    /// system data, allowing different onboarding scenarios
    /// to be exercised without accessing real enterprise systems.
    /// </summary>
    public sealed class EnterpriseData
    {
        private readonly Employee[] _employees =
        [
            new("EMP-1042", "Engineering",
                "Software Engineer", "Active"),

            new("EMP-1043", "Finance",
                "Finance Analyst", "Active"),

            new("EMP-1044", "Engineering",
                "Research Engineer", "Active"),

            new("EMP-1045", "Engineering",
                "Software Engineer", "Inactive"),

            new("EMP-1046", "Engineering",
                "Software Engineer", "Active")
        ];

        private readonly OnboardingPolicy[] _policies =
        [
            new(
                "Engineering",
                "Software Engineer",
                [
                    new("SourceControl", "Contributor"),
                    new("EngineeringWiki", "Reader"),
                    new("IssueTracker", "Contributor")
                ]),

            new(
                "Finance",
                "Finance Analyst",
                [
                    new("FinanceLedger", "Reader"),
                    new("ExpensePortal", "Contributor")
                ])
        ];

        private readonly Dictionary<string, IReadOnlyList<Entitlement>>
            _entitlements = new(StringComparer.Ordinal)
            {
                ["EMP-1042"] =
                [
                    new("EngineeringWiki", "Reader")
                ],

                ["EMP-1043"] =
                [
                    new("FinanceLedger", "Reader"),
                    new("ExpensePortal", "Contributor")
                ],

                ["EMP-1044"] = [],
                ["EMP-1045"] = [],
                ["EMP-1046"] = []
            };

        public Employee? GetEmployee(string employeeId)
        {
            return _employees.FirstOrDefault(
                employee => employee.EmployeeId == employeeId);
        }

        public OnboardingPolicy? GetPolicy(
            string department,
            string role)
        {
            return _policies.FirstOrDefault(
                policy =>
                    policy.Department == department &&
                    policy.Role == role);
        }

        public IReadOnlyList<Entitlement> GetEntitlements(
            string employeeId)
        {
            return _entitlements.TryGetValue(
                employeeId, out var entitlements)
                    ? entitlements
                    : [];
        }
    }
}