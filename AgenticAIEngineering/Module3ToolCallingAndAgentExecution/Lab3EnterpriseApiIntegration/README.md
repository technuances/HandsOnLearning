# Module 3 — Lab 3: Building an Agent with Enterprise API Integration

**Course:** Agentic AI Engineering | Tech Nuances™

## Objective

Build a provider-independent employee onboarding agent that interacts with enterprise HTTP APIs, performs multi-step tasks, executes independent read operations concurrently and controls state-changing operations within defined execution boundaries.

The implementation uses .NET, Microsoft Foundry model deployments and simulated enterprise systems, without relying on an agentic framework.

## Problem statement

An enterprise wants to streamline employee onboarding across its HR, identity and service management systems.

Given an employee ID, the agent must:

1. Retrieve the employee's department, role and employment status.
2. Determine whether the employee is eligible for onboarding.
3. Retrieve the applicable onboarding policy and existing application entitlements.
4. Identify the missing entitlements.
5. If submission is explicitly permitted, create an onboarding request for the missing access.
6. Report the outcome, including unresolved failures.

Creating an onboarding request does not grant application access. The request is submitted with the lifecycle status **PendingApproval**.

## Architecture

~~~text
                           Program (composition root)
                                       |
                           AgentDefinition + policies
                                       |
                                  AgentRuntime
                                       |
                           +-----------+-----------+
                           |                       |
                       IModelClient            ToolExecutor
                           |                       |
                +----------+----------+        ToolRegistry
                |          |          |            |
             OpenAI      Claude    Scripted   OnboardingTools
             adapter     adapter   test double     |
                |          |              EnterpriseApiClient
                |          |                       |
           Azure OpenAI  Claude           EnterpriseApis (HTTPS)
           (Foundry)     (Foundry)          HR | Identity | SM
~~~

The scripted model client provides deterministic model responses for integration self-tests. Models are substituted without changing the agent runtime or enterprise tools.

### Projects

| Project | Responsibility |
| --- | --- |
| OnboardingAgent | Console application containing the agent, runtime, model adapters, tool execution and enterprise integration |
| EnterpriseApis | ASP.NET Core Minimal APIs backed by simulated enterprise data |

The agent project contains:

| Folder | Responsibility |
| --- | --- |
| Agents | Agent instructions and execution policies |
| Runtime | Agent lifecycle, interaction history, usage and run status |
| Models | Provider-independent inference and message contracts |
| ModelIntegration | HTTP clients, provider adapters and model resolution |
| Tools | Tool definitions, argument validation, registry, scheduling and outcomes |
| EnterpriseIntegration | HTTP client for the simulated enterprise systems |
| Testing | Onboarding integration self-tests and controlled HTTP failure injection |

## Prerequisites

- Visual Studio with the .NET SDK and ASP.NET Core development tools.
- For live model execution: Azure CLI and an Azure subscription with access to Microsoft Foundry.
- For live model execution, two model deployments accessible using Microsoft Entra ID:
  - Azure OpenAI (validated with gpt-5.4-mini).
  - Claude (validated with claude-haiku-5-5, Hosted on Azure, Data Zone Standard).
- For live model execution, permission to invoke the models on their respective Foundry resources.

The scripted self-tests require the local EnterpriseApis service and its trusted HTTPS certificate, but do not require Azure CLI authentication or live model deployments.

The implementation targets .NET 8 to reproduce this lab with Visual Studio 2022. This is a local learning exercise; .NET 8 is out of support. Use a supported .NET release for deployment.

Model availability, deployment types, quota and regional support vary by subscription and region. The two providers may be deployed in different Foundry resources. No model API keys are required for local Entra ID-based authentication.

## Local configuration and execution

### 1. Verify authentication and HTTPS

For live model execution, sign in to Azure CLI with your development identity. Azure sign-in is not needed for the scripted self-tests.

~~~powershell
az login
az account show
dotnet dev-certs https --check --trust
~~~

If there is no trusted HTTPS development certificate, run:

~~~powershell
dotnet dev-certs https --trust
~~~

### 2. Configure the agent

The application reads appsettings.json, followed by environment variables that override file-based configuration. Keep resource-specific values out of the public repository.

The configuration structure is:

~~~json
{
  "EnterpriseApi": {
    "BaseUrl": "https://localhost:57187/",
    "TimeoutSeconds": 5
  },
  "Models": {
    "AzureOpenAI": {
      "Endpoint": "<Azure OpenAI resource endpoint>",
      "Deployment": "gpt-5.4-mini"
    },
    "Claude": {
      "Endpoint": "<Claude Messages API endpoint>",
      "Deployment": "claude-haiku-5-5"
    }
  }
}
~~~

For Azure OpenAI, use the resource endpoint expected by AzureOpenAIClient (the client constructs the Chat Completions path). For Claude, use the complete Messages API URI from the deployment details.

For live runs, both models must be configured because the current composition root registers both adapters before selecting one. Only the selected provider is invoked. The self-test execution path does not initialize either provider.

For example, set the environment overrides in PowerShell:

~~~powershell
$env:Models__AzureOpenAI__Endpoint = "https://<openai-resource>.openai.azure.com/"
$env:Models__AzureOpenAI__Deployment = "gpt-5.4-mini"
$env:Models__Claude__Endpoint = "https://<claude-resource>.services.ai.azure.com/anthropic/v1/messages"
$env:Models__Claude__Deployment = "claude-haiku-5-5"
~~~

Replace the placeholders with your actual deployment values. For Visual Studio debugging, supply equivalent overrides in the local launch environment, or use a local, uncommitted copy of the configuration file. The agent uses AzureCliCredential for local authentication.

### 3. Start the enterprise APIs

Open the solution in Visual Studio and start EnterpriseApis. Keep the service running while executing the agent.

Alternatively, from the EnterpriseApis project directory:

~~~powershell
dotnet run --launch-profile EnterpriseApis
~~~

Verify that the API is listening at https://localhost:57187:

~~~powershell
Invoke-RestMethod "https://localhost:57187/api/hr/employees/EMP-1042"
~~~

Change EnterpriseApi:BaseUrl if a different local HTTPS port is configured.

### 4. Run the agent

In Visual Studio, set OnboardingAgent as the startup project and select either the OpenAIOnboarding or ClaudeOnboarding launch profile.

The launch profiles select the provider through Models__Provider and pass the employee ID and optional --submit flag as command-line arguments.

Alternatively, from the agent project directory, using the environment overrides set earlier:

~~~powershell
# Read-only planning mode
$env:Models__Provider = "openai"
dotnet run --no-launch-profile -- EMP-1042

# Submit missing entitlements for approval using OpenAI
dotnet run --no-launch-profile -- EMP-1042 --submit

# Run the same task using Claude
$env:Models__Provider = "claude"
dotnet run --no-launch-profile -- EMP-1042 --submit
~~~

The employee ID is a runtime input. Omitting --submit prevents state-changing operations and limits the agent to read-only planning.

## Example execution

For employee EMP-1042 (Engineering, Software Engineer):

| Application | Required access | Existing access | Expected action |
| --- | --- | --- | --- |
| SourceControl | Contributor | None | Request access |
| EngineeringWiki | Reader | Reader | None |
| IssueTracker | Contributor | None | Request access |

An illustrative execution sequence is:

~~~text
Model invocation 1 → get_employee
Model invocation 2 → get_onboarding_policy + get_existing_entitlements (parallel)
Model invocation 3 → create_onboarding_request
Model invocation 4 → final summary
~~~

Models may select a different valid sequence. The runtime imposes an overall model-invocation and tool-call budget. The executor bounds concurrency and rejects mixed batches containing state-changing operations.

A successful submission creates a request with status PendingApproval. The application prints the model-generated summary, execution counters, token usage and the actual state-changing tool result independently.

## Enterprise API contracts

| Method | Route | Purpose |
| --- | --- | --- |
| GET | /api/hr/employees/{employeeId} | Employee details |
| GET | /api/hr/onboarding-policies?department={department}&role={role} | Applicable policy |
| GET | /api/identity/employees/{employeeId}/entitlements | Existing entitlements |
| POST | /api/service-management/onboarding-requests | Create an onboarding request |
| GET | /api/service-management/onboarding-requests/{requestId} | Retrieve a request |
| GET | /api/service-management/onboarding-requests/by-operation/{operationId} | Reconcile an operation outcome |

The POST operation requires a GUID-valued Idempotency-Key header. The application generates the operation identifier once per agent run and does not allow the model to control it.

The request identifier is a separate identifier generated by the Service Management system.

### Idempotency and duplicate prevention

- A new valid request returns HTTP 201.
- Replaying the same operation ID with the same payload returns the existing request (HTTP 200).
- Reusing an operation ID with a different payload is rejected (HTTP 409).
- A new operation ID with the same entitlements and a matching pending request also returns the existing request (HTTP 200).
- Conflicting pending requests are rejected.

To observe business-level duplicate prevention, run the same employee onboarding task with both live model providers, with --submit, while keeping the same EnterpriseApis process running. The second execution has a new operation ID but should return the original request ID.

### Failure handling

The tool executor validates arguments, enforces employee scope and controls concurrency and side effects. The enterprise service enforces the underlying business rules.

An ambiguous write failure triggers an operation lookup. If the lookup confirms the request, the tool reports the reconciled result. If the outcome remains uncertain, the run stops rather than initiating another write blindly. A missing operation record is not, by itself, proof that an ambiguous write never committed.

The enterprise HTTP client preserves HTTP status codes, including non-success responses with empty bodies, so an expected HTTP 404 (Not Found) is not mistaken for a JSON deserialization failure.

## Scripted model integration self-tests

The self-tests exercise the agent runtime, scheduling, tool policies and enterprise HTTP integration without invoking OpenAI or Claude. The scripted model returns predefined tool requests and final responses; the EnterpriseApis service is real HTTP infrastructure backed by simulated data.

### Run the self-tests

1. Restart EnterpriseApis to obtain a clean in-memory data store.
2. Keep EnterpriseApis running and verify its HTTPS endpoint as described in the local execution steps.
3. In Visual Studio, select the OnboardingSelfTest launch profile for the OnboardingAgent startup project.

Alternatively, run from the agent project directory:

~~~powershell
dotnet run --no-launch-profile -- --self-test
~~~

The self-test path uses the EnterpriseApi configuration in appsettings.json (with environment overrides), but bypasses live model selection and Azure authentication.

### Test scenarios

| Scenario | Expected outcome |
| --- | --- |
| Normal scripted onboarding | Four model invocations, four successful tool calls and a request in PendingApproval |
| Read-only execution policy | A scripted state-changing tool call is rejected; lookup by operation ID returns HTTP 404 |
| Timeout after a successful submission | Operation lookup confirms the existing request; the tool reports a reconciled success and the runtime completes |
| Timeout with failed reconciliation | The runtime stops with UnknownOutcome; an independent verification lookup confirms the upstream request exists |
| Duplicate prevention | Separate operation IDs for the same pending entitlement request resolve to the same request ID |

The test-only PostCommitTimeoutHandler intercepts a successful upstream POST response and withholds it until the HTTP client's timeout. An optional failure on the subsequent operation lookup exercises the unresolved-outcome path. This simulates a lost response after successful processing, rather than a server-side failure before processing.

With the default five-second timeout, the two timeout scenarios intentionally take about ten seconds in total, in addition to normal API call overhead.

Expected final console output:

~~~text
All onboarding self-tests passed.
~~~

These tests verify runtime behavior under deterministic model outputs; they do not evaluate the quality of model reasoning or guarantee that every live-model run follows the same invocation sequence.

## Approval and deployment boundaries

PendingApproval is the handover point to an independently governed approval workflow. The agent cannot approve its own request or grant entitlements. Reviewer authorization, approval/rejection endpoints and subsequent access provisioning belong to the enterprise management workflow and are outside this lab's scope.

The application runs locally and consumes live Microsoft Foundry model deployments for the OpenAI and Claude scenarios. Containerization, cloud application hosting, workload managed identities and production operational controls are deferred to the capstone project, where they can be demonstrated together.

## Validation and limitations

The normal onboarding flow has been exercised with both live model providers, and the scripted integration self-tests have passed, including controlled state changes, timeout reconciliation, unresolved outcomes and duplicate prevention.

EnterpriseApis uses in-memory simulated data and has no production authentication or authorization layer. State is lost when the service restarts, and operation deduplication is not durable across replicas. Do not expose the simulated APIs publicly or use real employee data.

A completed agent run means that the runtime reached a final model response; it is not, by itself, proof that the business task succeeded. Inspect actual tool outcomes to establish the operational result.

For production, use persistent transactional storage, authenticated and authorized enterprise endpoints, least-privilege workload identities, appropriate observability, and explicit approval and provisioning workflows.
