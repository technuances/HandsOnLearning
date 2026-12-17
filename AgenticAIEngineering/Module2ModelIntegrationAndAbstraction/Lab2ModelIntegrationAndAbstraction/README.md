# Lab 2 — Building a Provider-Independent Model Integration Layer

## Objective

Decouple agent execution from provider-specific model APIs
by introducing application-defined model contracts,
a model interface and concrete implementations.

## Scenario

An incident investigation agent investigates increased
Checkout Service latency by querying simulated monitoring
data and generating a diagnostic summary.

The focus of this lab is model integration and abstraction,
rather than the incident investigation logic itself.

## Architecture

AgentRuntime
    |
    v
IModelClient
    |
    +-- AzureOpenAIChatCompletionsAdapter
    |       |
    |       v
    |   AzureOpenAIClient
    |       |
    |       v
    |   Azure OpenAI Service
    |
    +-- ScriptedModelClient (offline testing)

## Key Components

| Component | Responsibility |
|---|---|
| Model contracts | Provider-independent requests, responses and messages |
| IModelClient | Model invocation abstraction |
| AzureOpenAIClient | Authentication and HTTP communication |
| AzureOpenAIChatCompletionsAdapter | Provider-specific transformations |
| AgentDefinition | Declarative agent configuration |
| ModelResolver | Model lookup and capability validation |
| AgentRuntime | Model and tool execution orchestration |
| ScriptedModelClient | Deterministic model substitution for testing |

## Prerequisites

- .NET 8 SDK (original lab target)
- Azure CLI
- Azure OpenAI model deployment
- Appropriate Azure permissions for model inference

.NET 8 is retained for compatibility with the original lab
implementation. Use a supported .NET release for new
production applications.

## Running Offline Tests

No Azure credentials or model connectivity are required.

```powershell
dotnet run -- --self-test
```

## Running Live Inference

Authenticate using Azure CLI if not already authenticated.

```powershell
az login
```

Configure the following environment variables:

```powershell
$env:AZURE_OPENAI_ENDPOINT = "<Azure OpenAI resource endpoint>"
$env:AZURE_OPENAI_DEPLOYMENT = "<Deployment name>"
$env:AZURE_AUTH_MODE = "AzureCli"
```

Run the application:

```powershell
dotnet run
```

The endpoint should be the resource base URL, without
the Chat Completions API path.

## Suggested Experiments

1. Change the configured model deployment.
2. Specify an unregistered model key.
3. Register a model without tool-calling capability.
4. Modify the maximum number of model invocations.
5. Debug the interaction using the scripted model.

## Key Learning Outcomes

- Separate agent orchestration from model-specific protocols.
- Normalize model requests, responses and token usage.
- Resolve models and validate declared capabilities.
- Substitute model implementations without modifying
  the agent runtime.
- Test agent execution independently of live inference.

## Scope

This implementation supports non-streaming inference
and sequential tool execution.

Dynamic model routing, fallback, streaming and additional
provider adapters are potential extensions, rather than
requirements of this lab.