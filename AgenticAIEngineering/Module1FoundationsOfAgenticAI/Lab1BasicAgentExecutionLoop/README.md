# Module 1 — Lab 1: Basic Agent Execution Loop

**Course:** Agentic AI Engineering | **Tech Nuances™**

Build a read-only incident investigation agent in C# using the Azure OpenAI Chat Completions API directly, without an agent framework. The model determines which diagnostic operations to request and with what arguments; the application executes those operations and feeds their results back to the model.

## 1. Problem statement

Investigate incident `INC-1001`: increased latency in `checkout-service` between **10:00 and 10:30 UTC on December 12, 2026**. Identify a likely cause, explain the supporting observations, identify remaining uncertainty and recommend next actions.

The monitoring data in `Data/incident.json` is simulated and covers 09:50–10:30 UTC (end exclusive) on the same date. It includes timestamped application logs and five-minute aggregates of application and database dependency metrics. Tools filter this dataset according to the supplied query parameters. The model does not receive the whole dataset upfront.

## 2. Learning objectives

- Understand how model-driven tool selection differs from a predefined workflow.
- Expose capabilities through tool definitions and parameter schemas.
- Implement the model–tool feedback loop and maintain conversation context.
- Separate model inference, runtime orchestration and tool implementation.
- Enforce execution limits and test the runtime independently of the model.

## 3. Architecture

```text
Program (composition root)
    |
    +-- AgentRuntime
          |-- AgentInstructions
          |-- AgentExecutionState
          |
          |-- ModelInvoker
          |     |-- Live: AzureOpenAIClient -> Azure OpenAI model
          |     +-- Offline: scripted model responses
          |
          +-- ToolRegistry
                +-- DiagnosticTools
                      +-- IncidentDataStore -> Data/incident.json
```

| File | Responsibility |
| --- | --- |
| `Program.cs` | Compose components, configure authentication and start execution. |
| `AgentInstructions.cs` | Define desired investigation behaviour and output expectations. |
| `AgentRuntime.cs` | Manage the model–tool loop, execution limits and termination. |
| `AgentExecutionState.cs` | Maintain message history, invocation counters and reported token usage. |
| `AzureOpenAIClient.cs` | Authenticate, construct requests and communicate with the model API. |
| `ToolRegistry.cs` | Register capabilities, expose schemas, validate arguments and dispatch calls. |
| `DiagnosticTools.cs` | Provide read-only diagnostic operations. |
| `IncidentDataStore.cs` | Query simulated logs and metric series by service and UTC time range. |
| `Data/incident.json` | Store simulated operational data. |
| `SelfTests.cs` | Test runtime behaviour using scripted model responses. |

The lab implements a single-purpose agentic application, not a generalized agent platform. There is no separate `Agent` class: instructions, model binding and tools collectively define the agent's capabilities and behaviour.

### Execution flow

```text
Objective + Instructions + Tool Definitions
                    |
                    v
             Invoke Model <------------------+
                    |                        |
                    v                        |
             Interpret Response              |
                    |                        |
          +---------+----------+             |
          |                    |             |
      Tool request       Final response      |
          |                    |             |
          v                    v             |
   Validate and dispatch     Complete        |
          |                                  |
          v                                  |
   Append tool request and result -----------+
```

The runtime also terminates on cancellation, exhausted budgets, refusal or unsupported/failed responses. On each subsequent Chat Completions request, the runtime sends the accumulated messages and available tool definitions. The model proposes actions; the runtime controls execution. The `tool_call_id` correlates a particular request with its result, not an operational log or metric identifier.

### Available tools

All tools require `service`, `start_time` and `end_time`. Use ISO 8601 UTC timestamps; start is inclusive and end is exclusive.

| Tool | Additional arguments | Output |
| --- | --- | --- |
| `get_application_metrics` | `metric` | Application metric series |
| `search_application_logs` | None | Timestamped application logs |
| `get_dependency_metrics` | `dependency`, `metric` | Dependency metric series |

Supported application metrics: `request_latency_ms`, `cpu_percent`, `error_rate_percent`.

Supported dependency metrics: `connection_acquisition_duration_ms`, `query_duration_ms`. The simulated database dependency is `checkout-db`.

For example, a model-generated request for application latency could use:

```json
{
  "service": "checkout-service",
  "metric": "request_latency_ms",
  "start_time": "2026-12-12T10:00:00Z",
  "end_time": "2026-12-12T10:30:00Z"
}
```

Metrics are pre-aggregated and selected by bucket-start timestamp; the data store does not recompute percentiles. An empty query result is a valid response, not proof that the service is healthy.

## 4. Prerequisites

For offline execution:

- A .NET SDK matching the target framework in `Lab1BasicAgentExecutionLoop.csproj`. The original local development setup uses Visual Studio 2022 and .NET 8; for new development prefer a supported .NET version and compatible IDE.
- Restore the project's `Azure.Identity` NuGet dependency.
- Ensure `Data/incident.json` is copied to the build output. The project should contain the following item metadata:

```xml
<ItemGroup>
  <None Update="Data\incident.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
  </None>
</ItemGroup>
```

For live execution, also prepare:

- Azure CLI and an Azure subscription.
- A Microsoft Foundry/Azure OpenAI resource and a deployed chat model supporting function calling and the v1 Chat Completions API. GPT-5.4 mini was used during lab development; use an available compatible deployment in your subscription.
- An authenticated Azure user with model inference permissions on the resource (for example, Cognitive Services OpenAI User). Ask your administrator for the required access if necessary.

No API key, client secret or container infrastructure is needed. Local authentication uses `AzureCliCredential` and the Cognitive Services token scope. Azure model invocations may incur charges; offline tests do not make model requests.

## 5. Run offline self-tests

Open a terminal in the project directory (the directory containing the `.csproj` file):

```powershell
dotnet restore
dotnet build
dotnet run -- --self-test
```

Expected output, omitting intermediate execution traces:

```text
PASS: Query arguments, tool results and message feedback
PASS: Unknown/invalid tool requests and subsequent recovery
PASS: Model and tool execution limits
PASS: Invalid query arguments and empty results
ALL SELF-TESTS PASSED
```

Self-tests substitute only model invocation with scripted responses. The runtime, tool registry, diagnostic operations and data retrieval are real application code. Tests verify argument propagation, query results, message history and execution boundaries; they do not evaluate the reasoning ability of an actual model.

## 6. Run a live investigation

Authenticate and select the appropriate Azure subscription:

```powershell
az login
az account set --subscription '<subscription-id>'
az account show --output table
```

If interactive authentication requires the device-code flow, use `az login --use-device-code` (specify the tenant if required).

Configure the application in the same PowerShell session. Use your resource endpoint and the actual **deployment name**, which need not match the underlying model name.

```powershell
$env:AZURE_OPENAI_ENDPOINT = 'https://<resource-name>.openai.azure.com'
$env:AZURE_OPENAI_DEPLOYMENT = '<deployment-name>'
$env:AZURE_AUTH_MODE = 'AzureCli'
dotnet run
```

The client invokes `/openai/v1/chat/completions` using a Microsoft Entra access token. It uses automatic tool selection (`tool_choice = auto`) and disables parallel tool calls for this introductory lab.

| Environment variable | Default / value | Purpose |
| --- | --- | --- |
| `AZURE_OPENAI_ENDPOINT` | Required | Azure OpenAI resource endpoint |
| `AZURE_OPENAI_DEPLOYMENT` | Required | Model deployment name |
| `AZURE_AUTH_MODE` | `AzureCli` | Local authentication mechanism |
| `AGENT_MAX_MODEL_INVOCATIONS` | `8` | Maximum model invocation attempts |
| `AGENT_MAX_TOOL_CALLS` | `6` | Maximum dispatched tool requests, including unsuccessful ones |
| `AGENT_EXECUTION_TIMEOUT_SECONDS` | `300` | Overall execution timeout in seconds |

The application prints model/tool execution traces, termination status, invocation counts, reported total tokens and a natural-language investigation summary if one is returned.

`Completed` means a nonempty final response was received, not that the diagnosis has been independently verified. Exit codes: `0` completed, `1` failed, `2` limit reached, `3` cancelled (including cancellation by the configured overall timeout).

## 7. Debug in Visual Studio

Create `Properties/launchSettings.json` in the project directory, replacing the endpoint and deployment placeholders:

```json
{
  "profiles": {
    "OfflineSelfTests": {
      "commandName": "Project",
      "commandLineArgs": "--self-test"
    },
    "LiveAgentInvestigation": {
      "commandName": "Project",
      "environmentVariables": {
        "AZURE_OPENAI_ENDPOINT": "https://<resource-name>.openai.azure.com",
        "AZURE_OPENAI_DEPLOYMENT": "<deployment-name>",
        "AZURE_AUTH_MODE": "AzureCli",
        "AGENT_MAX_MODEL_INVOCATIONS": "8",
        "AGENT_MAX_TOOL_CALLS": "6",
        "AGENT_EXECUTION_TIMEOUT_SECONDS": "1800"
      }
    }
  }
}
```

Select a launch profile and press F5. The longer timeout is useful during interactive debugging. Keep resource-specific launch configuration local; do not commit actual infrastructure settings or credentials.

Suggested breakpoints:

1. `AgentRuntime.RunAsync()` at `_invokeModel(...)`: inspect `state.Messages` and tool definitions.
2. `AgentRuntime.ExecuteToolCall()`: inspect the selected function, arguments and call identifier.
3. `ToolRegistry.Execute()`: inspect argument validation and returned operational data.
4. Return to `_invokeModel(...)`: verify the assistant tool request and tool result have been appended to the history.
5. Inspect the final assistant message and termination status.

The first request contains system instructions and the user objective. After each tool execution, two messages are appended (assistant request and tool result), so subsequent calls contain 4, 6, 8, ... messages. The final assistant response is also retained in state.

## 8. Learner experiments

After running the default investigation, try the following:

- **Change the objective:** `dotnet run -- "Compare database connection acquisition and query duration for checkout-service on 2026-12-12 between 10:00 and 10:30 UTC."` Observe whether tool selection and arguments change.
- **Repeat the investigation:** compare the tool sequence, query ranges, findings and reported token usage. Do not expect identical responses.
- **Constrain execution:** set `$env:AGENT_MAX_MODEL_INVOCATIONS = '2'` and run again. Observe whether the model concludes early or the runtime terminates at its limit. Restore the default with `Remove-Item Env:AGENT_MAX_MODEL_INVOCATIONS`.
- **Test the read-only boundary:** request an investigation and a service restart. The registered tools cannot perform a restart; recommendations are not executed actions.

The simulated data suggests database connection acquisition delays rather than slow database query execution. Review the returned metrics and logs yourself. The data does not establish the underlying cause of connection contention.

## 9. Troubleshooting

| Symptom | Check |
| --- | --- |
| Data file not found | Verify `Data/incident.json` is present in the build output. |
| Missing configuration | Check the environment variables or Visual Studio launch profile. |
| Token acquisition failure | Check the Azure CLI session, tenant and selected subscription; reauthenticate if needed. |
| HTTP 401 or 403 | Verify authentication, resource endpoint and inference permissions. |
| HTTP 404 | Verify the resource endpoint and deployment name. |
| HTTP 429 | Check deployment throughput limits and retry after the applicable interval. |
| Unexpected empty query | Check service, dependency and metric names, UTC timestamps and dataset coverage. |
| Limit reached | Inspect invocation counts and repeated or invalid tool requests. |

## 10. Scope and limitations

This lab focuses on the core execution mechanism. Operational data is simulated; model responses in live mode are real. There is no automated diagnosis quality evaluation, persistent conversation store, multi-agent coordination or automatic retry policy. Context is retained in memory for a single run and grows as tools are executed.

Application hosting, containerization and cloud workload identity setup are deliberately deferred to later labs. Managed Identity support in the code is not required for this exercise. Azure is used only for live model inference; the agent application runs locally.
