// A couple of important decisions in this implementation:
//-Employee scope: The model cannot switch the onboarding operation to another employee simply by supplying a different ID.
//- Business validation: The Service Management API remains responsible for verifying eligibility and whether the requested entitlements are correct. We don't rely on the model to enforce those business rules.
//- Idempotency: The operation identifier is application-controlled and is deliberately absent from the model-facing tool schema.
using System.Text.Json;
using OnboardingAgent.EnterpriseIntegration;
using OnboardingAgent.Models;

namespace OnboardingAgent.Tools
{
    /// <summary>
    /// Defines the tools available to the onboarding agent
    /// and maps model-generated requests to enterprise APIs.
    /// </summary>
    public static class OnboardingTools
    {
        public static ToolRegistry Create(EnterpriseApiClient client)
        {
            return new ToolRegistry(
            [
                CreateEmployeeTool(client),
                CreatePolicyTool(client),
                CreateEntitlementsTool(client),
                CreateOnboardingRequestTool(client)
            ]);
        }

        private static RegisteredTool CreateEmployeeTool(
            EnterpriseApiClient client)
        {
            return new RegisteredTool(
                Define(
                    "get_employee",
                    "Retrieves an employee's department, role " +
                    "and employment status using their employee ID.",
                    """
                    {
                        "type": "object",
                        "properties": {
                            "employeeId": { "type": "string" }
                        },
                        "required": ["employeeId"],
                        "additionalProperties": false
                    }
                    """),
                ToolSideEffect.ReadOnly,
                async (arguments, context, cancellationToken) =>
                {
                    string employeeId =
                        ReadEmployeeId(arguments, context);

                    var response = await client.GetEmployeeAsync(
                        employeeId, cancellationToken);

                    return ToResult(
                        response, ToolSideEffect.ReadOnly);
                });
        }

        private static RegisteredTool CreatePolicyTool(
            EnterpriseApiClient client)
        {
            return new RegisteredTool(
                Define(
                    "get_onboarding_policy",
                    "Retrieves the application entitlements required " +
                    "for a specific department and job role.",
                    """
                    {
                        "type": "object",
                        "properties": {
                            "department": { "type": "string" },
                            "role": { "type": "string" }
                        },
                        "required": ["department", "role"],
                        "additionalProperties": false
                    }
                    """),
                ToolSideEffect.ReadOnly,
                async (arguments, context, cancellationToken) =>
                {
                    string department =
                        ReadString(arguments, "department");

                    string role =
                        ReadString(arguments, "role");

                    var response =
                        await client.GetOnboardingPolicyAsync(
                            department, role, cancellationToken);

                    return ToResult(
                        response, ToolSideEffect.ReadOnly);
                });
        }

        private static RegisteredTool CreateEntitlementsTool(
            EnterpriseApiClient client)
        {
            return new RegisteredTool(
                Define(
                    "get_existing_entitlements",
                    "Retrieves the application entitlements " +
                    "currently assigned to an employee.",
                    """
                    {
                        "type": "object",
                        "properties": {
                            "employeeId": { "type": "string" }
                        },
                        "required": ["employeeId"],
                        "additionalProperties": false
                    }
                    """),
                ToolSideEffect.ReadOnly,
                async (arguments, context, cancellationToken) =>
                {
                    string employeeId =
                        ReadEmployeeId(arguments, context);

                    var response = await client.GetEntitlementsAsync(
                        employeeId, cancellationToken);

                    return ToResult(
                        response, ToolSideEffect.ReadOnly);
                });
        }

        private static RegisteredTool CreateOnboardingRequestTool(
            EnterpriseApiClient client)
        {
            return new RegisteredTool(
                Define(
                    "create_onboarding_request",
                    "Creates an onboarding request for missing " +
                    "application entitlements. The request is " +
                    "submitted for approval; access is not granted.",
                    """
                    {
                        "type": "object",
                        "properties": {
                            "employeeId": {
                                "type": "string"
                            },
                            "requestedEntitlements": {
                                "type": "array",
                                "items": {
                                    "type": "object",
                                    "properties": {
                                        "application": {
                                            "type": "string"
                                        },
                                        "accessLevel": {
                                            "type": "string"
                                        }
                                    },
                                    "required": [
                                        "application",
                                        "accessLevel"
                                    ],
                                    "additionalProperties": false
                                }
                            }
                        },
                        "required": [
                            "employeeId",
                            "requestedEntitlements"
                        ],
                        "additionalProperties": false
                    }
                    """),
                ToolSideEffect.StateChanging,
                async (arguments, context, cancellationToken) =>
                {
                    string employeeId =
                        ReadEmployeeId(arguments, context);

                    var entitlements = ReadEntitlements(arguments);

                    // The operation ID comes from trusted execution
                    // context, not from the model-generated arguments.
                    return await CreateAndReconcileAsync(   client,
                                                            context,
                                                            employeeId,
                                                            entitlements,
                                                            cancellationToken);
                });
        }

        private static async Task<ToolExecutionResult> CreateAndReconcileAsync(
                                                                            EnterpriseApiClient client,
                                                                            ToolExecutionContext context,
                                                                            string employeeId,
                                                                            IReadOnlyList<RequestedEntitlement> entitlements,
                                                                            CancellationToken cancellationToken)
        {
            string failureReason;

            try
            {
                var response =
                    await client.CreateOnboardingRequestAsync(
                        context.OnboardingOperationId,
                        employeeId,
                        entitlements,
                        cancellationToken);

                ToolExecutionResult result = ToResult(
                    response, ToolSideEffect.StateChanging);

                if (result.Outcome != ToolOutcome.UnknownOutcome)
                {
                    return result;
                }

                failureReason = $"HTTP {response.StatusCode}";
            }
            catch (Exception ex) when (
                ex is HttpRequestException or
                      OperationCanceledException or
                      JsonException or IOException)
            {
                failureReason = ex.GetType().Name;
            }

            // Respect application cancellation rather than starting
            // another upstream operation after cancellation.
            if (cancellationToken.IsCancellationRequested)
            {
                return UnknownOperationOutcome(
                    context,
                    "Execution cancelled. The operation may have completed.");
            }

            Console.WriteLine(
                $"[Reconciling Operation] " +
                $"{context.OnboardingOperationId}: {failureReason}");

            try
            {
                // A separate HTTP request has its own timeout budget.
                var lookup = await client.GetByOperationAsync(
                    context.OnboardingOperationId,
                    cancellationToken);

                if (lookup.StatusCode == 200)
                {
                    return new ToolExecutionResult(
                        ToolOutcome.Succeeded,
                        JsonSerializer.Serialize(new
                        {
                            status = "Succeeded",
                            reconciled = true,
                            operationId = context.OnboardingOperationId,
                            data = lookup.Body
                        }));
                }

                // A missing operation record does not necessarily
                // prove that an earlier request will not complete.
                return UnknownOperationOutcome(
                    context,
                    $"Reconciliation returned HTTP {lookup.StatusCode}.");
            }
            catch (Exception ex) when (
                ex is HttpRequestException or
                      OperationCanceledException or
                      JsonException or IOException)
            {
                return UnknownOperationOutcome(
                    context,
                    $"Reconciliation failed: {ex.GetType().Name}.");
            }
        }

        private static ToolExecutionResult UnknownOperationOutcome(
            ToolExecutionContext context,
            string message)
        {
            return new ToolExecutionResult(
                ToolOutcome.UnknownOutcome,
                JsonSerializer.Serialize(new
                {
                    status = "UnknownOutcome",
                    operationId = context.OnboardingOperationId,
                    message
                }));
        }

        private static ModelToolDefinition Define(
            string name,
            string description,
            string schema)
        {
            return new ModelToolDefinition(
                name,
                description,
                JsonSerializer.Deserialize<JsonElement>(schema));
        }

        private static string ReadString(
            JsonElement arguments,
            string propertyName)
        {
            if (arguments.ValueKind != JsonValueKind.Object ||
                !arguments.TryGetProperty(propertyName, out var value) ||
                value.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(value.GetString()))
            {
                throw new ToolArgumentException(
                    $"Required argument '{propertyName}' is invalid.");
            }

            return value.GetString()!;
        }

        private static string ReadEmployeeId(
            JsonElement arguments,
            ToolExecutionContext context)
        {
            string employeeId =
                ReadString(arguments, "employeeId");

            // Restrict this execution to the employee
            // associated with the original onboarding task.
            if (!string.Equals(
                    employeeId,
                    context.EmployeeId,
                    StringComparison.Ordinal))
            {
                throw new ToolArgumentException(
                    "Employee ID does not match the onboarding task.");
            }

            return employeeId;
        }

        private static IReadOnlyList<RequestedEntitlement>
            ReadEntitlements(JsonElement arguments)
        {
            if (arguments.ValueKind != JsonValueKind.Object ||
                !arguments.TryGetProperty(
                    "requestedEntitlements", out var values) ||
                values.ValueKind != JsonValueKind.Array ||
                values.GetArrayLength() == 0)
            {
                throw new ToolArgumentException(
                    "At least one requested entitlement is required.");
            }

            var entitlements = new List<RequestedEntitlement>();

            foreach (JsonElement value in values.EnumerateArray())
            {
                entitlements.Add(new RequestedEntitlement(
                    ReadString(value, "application"),
                    ReadString(value, "accessLevel")));
            }

            return entitlements;
        }

        private static ToolExecutionResult ToResult(
            EnterpriseApiResponse response,
            ToolSideEffect sideEffect)
        {
            ToolOutcome outcome = response.StatusCode switch
            {
                >= 200 and < 300 => ToolOutcome.Succeeded,

                // Expected business rejections from our API.
                400 or 404 or 409 => ToolOutcome.Rejected,

                // Other write failures may leave the operation
                // outcome uncertain.
                _ when sideEffect == ToolSideEffect.StateChanging =>
                    ToolOutcome.UnknownOutcome,

                _ => ToolOutcome.Failed
            };

            string content = JsonSerializer.Serialize(new
            {
                status = outcome.ToString(),
                httpStatusCode = response.StatusCode,
                data = response.Body
            });

            return new ToolExecutionResult(outcome, content);
        }
    }
}