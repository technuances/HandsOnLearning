using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using EnterpriseApis.Contracts;
using EnterpriseApis.Data;
using EnterpriseApis.Services;

namespace EnterpriseApis
{
    /// <summary>
    /// Hosts the simulated enterprise APIs consumed by
    /// the employee onboarding agent.
    /// </summary>
    internal class Program
    {
        static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Both components maintain shared in-memory state
            // for the lifetime of the API service instance.
            builder.Services.AddSingleton<EnterpriseData>();
            builder.Services.AddSingleton<OnboardingRequestService>();

            var app = builder.Build();

            MapHrEndpoints(app);
            MapIdentityEndpoints(app);
            MapServiceManagementEndpoints(app);

            app.Run();
        }

        private static void MapHrEndpoints(WebApplication app)
        {
            var hr = app.MapGroup("/api/hr");

            hr.MapGet(
                "/employees/{employeeId}",
                (string employeeId, EnterpriseData data) =>
                {
                    var employee = data.GetEmployee(employeeId);

                    return employee is null
                        ? Results.NotFound(new
                        {
                            code = "EMPLOYEE_NOT_FOUND",
                            message = "Employee not found."
                        })
                        : Results.Ok(employee);
                });

            hr.MapGet(
                "/onboarding-policies",
                (string department,
                 string role,
                 EnterpriseData data) =>
                {
                    var policy = data.GetPolicy(department, role);

                    return policy is null
                        ? Results.NotFound(new
                        {
                            code = "POLICY_NOT_FOUND",
                            message = "No applicable policy exists."
                        })
                        : Results.Ok(policy);
                });
        }

        private static void MapIdentityEndpoints(WebApplication app)
        {
            var identity = app.MapGroup("/api/identity");

            identity.MapGet(
                "/employees/{employeeId}/entitlements",
                (string employeeId, EnterpriseData data) =>
                {
                    if (data.GetEmployee(employeeId) is null)
                    {
                        return Results.NotFound(new
                        {
                            code = "EMPLOYEE_NOT_FOUND",
                            message = "Employee not found."
                        });
                    }

                    return Results.Ok(
                        data.GetEntitlements(employeeId));
                });
        }

        private static void MapServiceManagementEndpoints(
            WebApplication app)
        {
            var serviceManagement =
                app.MapGroup("/api/service-management");

            serviceManagement.MapPost(
                "/onboarding-requests",
                (CreateOnboardingRequest input,
                 HttpRequest request,
                 OnboardingRequestService service) =>
                {
                    // The caller provides a stable identifier
                    // that must be reused when retrying an operation.
                    if (!Guid.TryParse(
                        request.Headers["Idempotency-Key"].ToString(),
                        out Guid operationId) ||
                        operationId == Guid.Empty)
                    {
                        return Results.BadRequest(new
                        {
                            code = "INVALID_OPERATION_ID",
                            message = "A valid Idempotency-Key is required."
                        });
                    }

                    CreateRequestResult result =
                        service.Create(operationId, input);

                    return result.Outcome switch
                    {
                        CreateRequestOutcome.Created =>
                            Results.Created(
                                "/api/service-management/" +
                                $"onboarding-requests/{result.Request!.RequestId}",
                                result.Request),

                        CreateRequestOutcome.Existing =>
                            Results.Ok(result.Request),

                        CreateRequestOutcome.NotFound =>
                            Results.NotFound(new
                            {
                                code = "RESOURCE_NOT_FOUND",
                                message = result.Error
                            }),

                        CreateRequestOutcome.Conflict =>
                            Results.Conflict(new
                            {
                                code = "REQUEST_CONFLICT",
                                message = result.Error
                            }),

                        _ => Results.BadRequest(new
                        {
                            code = "INVALID_REQUEST",
                            message = result.Error
                        })
                    };
                });

            serviceManagement.MapGet(
                "/onboarding-requests/{requestId:guid}",
                (Guid requestId,
                 OnboardingRequestService service) =>
                {
                    var request = service.GetRequest(requestId);

                    return request is null
                        ? Results.NotFound()
                        : Results.Ok(request);
                });

            serviceManagement.MapGet(
                "/onboarding-requests/by-operation/{operationId:guid}",
                (Guid operationId,
                 OnboardingRequestService service) =>
                {
                    var request = service.GetByOperation(operationId);

                    return request is null
                        ? Results.NotFound()
                        : Results.Ok(request);
                });
        }
    }
}