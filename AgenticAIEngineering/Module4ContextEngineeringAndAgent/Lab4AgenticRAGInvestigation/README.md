# Module 4 — Lab 4: Context Engineering and Agentic RAG

**Course:** Agentic AI Engineering | Tech Nuances™

## Objective

Build an incident investigation agent that combines current operational evidence with enterprise knowledge retrieved on demand. The lab demonstrates how an agent can construct context progressively, formulate evidence-driven retrieval queries and produce a grounded investigation report within defined execution boundaries.

The implementation uses .NET, Microsoft Foundry model deployments and Azure AI Search, without relying on an agentic framework.

## Problem statement

An enterprise operates a Checkout Service that depends on a database and a payment gateway. When an alert indicates elevated application latency, engineers need to determine which dependency or subsystem may be contributing to the incident.

Given an incident ID, the agent must:

1. Retrieve the incident's operational context, including baseline and incident time windows.
2. Compare application and dependency metrics and examine relevant logs.
3. Identify information requirements that cannot be satisfied by operational evidence alone.
4. Retrieve relevant architecture documents, troubleshooting runbooks and historical incident records.
5. Perform additional focused retrieval when earlier results expose information gaps.
6. Report observed evidence, likely contributors, unresolved questions and recommended diagnostic steps, with source references.

The agent performs read-only investigation. It does not modify infrastructure, execute remediation or claim a confirmed root cause without supporting evidence.

All incident data and knowledge documents are simulated. Access to live production systems is not required.

## Architecture

The solution separates offline knowledge preparation from online investigation.

~~~text
OFFLINE KNOWLEDGE INGESTION

LabData/Knowledge
    |
    v
KnowledgeIngestion
    |-- Read document manifest and Markdown documents
    |-- Chunk documents by section
    |-- Generate embeddings ------------------> Embedding model
    |-- Provision index schema and upload
    v
Azure AI Search (knowledge index)


ONLINE INCIDENT INVESTIGATION

                         Program (composition root)
                                    |
                         AgentDefinition + policy
                                    |
                              AgentRuntime
                                    |
                +-------------------+-------------------+
                |                                       |
          IModelClient                         InvestigationToolRegistry
                |                                       |
          Chat adapter                     +------------+------------+
                |                          |                         |
          Generative model         Operational data tools     Knowledge search tool
                                           |                         |
                                    IIncidentDataProvider     KnowledgeRetrievalService
                                           |                   |-- Query rewriting
                                           v                   |-- Scoped retrieval
                                  LabData/Operational          v
                                                        IKnowledgeSearch
                                                         |           |
                                                         v           v
                                                   Embedding     Azure AI
                                                     model        Search

Tool results and their source identifiers are returned to the runtime
and included in subsequent model invocations.
~~~

The generative model interprets the available context and proposes tool calls. The runtime executes those calls, adds the results to the interaction history and invokes the model again. The model does not access operational files or the search index directly.

The embedding model and the generative model have different responsibilities and may be hosted in different Foundry resources.

### Solution structure

~~~text
Lab4AgenticRAGInvestigation/
├── Lab4AgenticRAGInvestigation.slnx
├── KnowledgeIngestion/
├── InvestigationAgent/
├── Shared/
├── LabData/
│   ├── Knowledge/
│   └── Operational/
└── README.md
~~~

| Project or directory | Responsibility |
| --- | --- |
| KnowledgeIngestion | Document ingestion, section-based chunking, embedding generation, index provisioning and document upload |
| InvestigationAgent | Agent definition, runtime, model integration, operational data access, knowledge retrieval, tools and evaluation |
| Shared | Common embedding abstractions, embedding client and knowledge index contract |
| LabData/Knowledge | Document manifest, architecture documentation, runbooks and historical incidents |
| LabData/Operational | Simulated incident metadata, baseline and incident metrics, and logs |

Both applications reference the Shared class library. The InvestigationAgent does not reference KnowledgeIngestion.

The knowledge index is a data contract between the ingestion and retrieval applications. Index provisioning belongs to KnowledgeIngestion; the investigation agent queries the existing index.

Operational data remains structured and is accessed through an incident data provider. The lab does not chunk or embed operational metrics and logs.

## Prerequisites

- Visual Studio 2026 (or a compatible IDE) and the .NET SDK matching the target framework in the project files.
- Azure CLI and access to an Azure subscription.
- A Microsoft Foundry generative model deployment (the lab uses `gpt-5.4-mini`).
- An embedding model deployment (`text-embedding-3-small`, with 1,536 dimensions).
- An Azure AI Search service with sufficient index and vector capacity and semantic ranking available for the semantic retrieval experiments.
- Microsoft Entra ID permissions to invoke both model deployments and provision, populate and query the search index.

The models need not reside in the same Foundry resource or region. Deployment availability, limits and pricing depend on the selected subscription, region and service configuration.

This lab runs locally and uses live cloud model and search services. No container deployment, agent hosting service or local enterprise HTTP API is required.

## Local configuration and execution

Run the following PowerShell commands from the directory containing the solution file unless indicated otherwise.

### 1. Authenticate against Azure

~~~powershell
az login
az account show
~~~

The applications use `AzureCliCredential` for local development. Ensure the signed-in identity has model inference permissions at the resources hosting the respective deployments.

For Azure AI Search, the lab uses Entra ID-based authentication and disables local API-key authentication.

The development identity performing ingestion requires the following roles on the search service:

| Role | Purpose |
| --- | --- |
| Search Service Contributor | Create and manage index definitions |
| Search Index Data Contributor | Upload and update indexed documents, and query the index |

The investigation agent only needs query access to an already populated index. In an environment with independent application identities, use the Search Index Data Reader role for retrieval rather than assigning provisioning or ingestion permissions to the runtime.

No model keys or search keys need to be stored in the application configuration. The service and environment filters used later in this lab narrow retrieval scope; they are not replacements for identity-based authorization or document-level access control.

### 2. Configure the applications

Set the values in the project's `appsettings.json` files using your own deployed resources.

**KnowledgeIngestion/appsettings.json**

~~~json
{
  "Models": {
    "AzureOpenAI": {
      "Endpoint": "https://<embedding-resource>.services.ai.azure.com",
      "EmbeddingDeployment": "text-embedding-3-small",
      "EmbeddingDimensions": 1536
    }
  },
  "Search": {
    "Endpoint": "https://<search-service>.search.windows.net",
    "IndexName": "checkout-knowledge-v1"
  }
}
~~~

**InvestigationAgent/appsettings.json**

~~~json
{
  "Models": {
    "AzureOpenAI": {
      "Endpoint": "https://<embedding-resource>.services.ai.azure.com",
      "EmbeddingDeployment": "text-embedding-3-small",
      "EmbeddingDimensions": 1536,
      "ChatEndpoint": "<chat-endpoint-used-by-AzureOpenAIClient>",
      "ChatDeployment": "gpt-5.4-mini"
    }
  },
  "Search": {
    "Endpoint": "https://<search-service>.search.windows.net",
    "IndexName": "checkout-knowledge-v1"
  }
}
~~~

The embedding endpoint is the resource base URL; the embedding client constructs the embeddings API request URL. For `ChatEndpoint`, retain the same endpoint format used by the AzureOpenAIClient from the model integration lab. Use the actual chat deployment name rather than assuming it is identical to the underlying model name.

Ensure both applications use the same embedding deployment, embedding dimensions and search index. Embeddings generated by different model versions should not be assumed to be compatible even if they have equal dimensions.

The project files copy the respective configuration and data files to their output directories. The KnowledgeIngestion application consumes the knowledge files; the InvestigationAgent consumes the operational files.

### 3. Build the solution

~~~powershell
dotnet build
~~~

Alternatively, open the solution in Visual Studio and build it there.

### 4. Ingest the knowledge documents

~~~powershell
dotnet run --project .\KnowledgeIngestion\KnowledgeIngestion.csproj --no-launch-profile
~~~

Alternatively, set KnowledgeIngestion as the startup project in Visual Studio and run it.

The ingestion application:

- Loads document metadata from the manifest.
- Splits each Markdown document into sections using its second-level headings.
- Constructs a stable chunk identifier and retains the source document metadata.
- Generates embeddings from the section content and its title/heading context.
- Creates or updates the search index and uploads the prepared records.

For the supplied dataset, expect **8 source documents and 22 indexed chunks**. The 1,536-dimensional vector field uses cosine similarity. The index also includes searchable text and metadata for scoped and semantic retrieval.

Re-running ingestion against the unchanged dataset regenerates embeddings and uploads records with the same chunk IDs. Existing records with those keys are replaced rather than duplicated. This simple ingestion process does not remove stale records when sections or documents are removed. Changes to chunking, identifiers, the embedding model or the index schema require an explicit reindexing or index-versioning strategy.

## Retrieval experiments

The InvestigationAgent also exposes retrieval and tool-test modes so individual capabilities can be examined independently of live generative model execution.

### 1. Lexical, vector and hybrid search

Run the same query using each retrieval mode:

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --search all "database connection acquisition timeout"
~~~

Use `lexical`, `vector` or `hybrid` instead of `all` to execute only the selected search mode.

| Mode | Behaviour |
| --- | --- |
| Lexical | Matches indexed text using lexical relevance |
| Vector | Generates an embedding for the query and retrieves similar indexed document vectors |
| Hybrid | Combines lexical and vector retrieval results |
| Semantic reranking | Reranks initial lexical or hybrid results using semantic relevance |

Compare which documents and chunks appear in the returned results and how their ordering changes. Scores from different retrieval algorithms are not directly comparable as measures of absolute relevance. Semantic reranker scores are separate from the initial search scores.

### 2. Query rewriting

First run a search with the original operational terminology:

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --search hybrid "pool ran out of connections"
~~~

Then enable rewriting:

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --search hybrid "pool ran out of connections" --rewrite
~~~

The query rewriter is a separate component that accepts an existing search query and returns an expanded query. The lab implements deterministic domain-specific terminology expansion rather than invoking another generative model. Compare the original query, rewritten query, applied expansions and retrieved results.

This is distinct from the agent's generative model formulating an initial search query during an inference cycle. The explicit rewriting stage operates on that generated query before executing retrieval. Rewriting preserves the original information objective and should not introduce unverified incident hypotheses.

### 3. Scoped retrieval

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --search hybrid "database connection pool" --scope CheckoutService Production
~~~

The dataset contains both a staging runbook and an Inventory Service runbook as distractors. Examine the effect of service and environment filtering on retrieved results.

### 4. Semantic reranking

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --search hybrid "database connection pool" --rewrite --scope CheckoutService Production --semantic
~~~

Compare the returned chunks with and without semantic reranking. Enable semantic ranking on the search service before running this experiment and verify the applicable usage limits. The lab exposes semantic reranking for lexical and hybrid retrieval.

## Operational data and tool inspection

Inspect an incident without invoking the generative model:

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --inspect-incident INC-1001
~~~

Repeat for `INC-1002`. Compare the metric aggregations, time windows, dependency dimensions and log events.

Exercise the investigation tools independently of model-driven orchestration:

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --test-tools INC-1001 "database connection acquisition timeout"
~~~

The tools expose three read-only capabilities:

| Tool | Responsibility |
| --- | --- |
| get_incident_metrics | Retrieve operational metric comparisons for the current incident |
| get_incident_logs | Retrieve application and dependency log evidence for the current incident |
| search_knowledge | Retrieve relevant enterprise knowledge for a model-generated search query |

The tool implementations are bound to the incident context supplied by the application. The model cannot replace that context by supplying an arbitrary incident ID, service or environment in the tool arguments.

The knowledge search tool applies query rewriting, hybrid search, service/environment scoping and semantic reranking. It returns the retrieved content along with document and chunk identifiers and retrieval metadata.

## Run the investigation agent

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --investigate INC-1001
~~~

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --investigate INC-1002
~~~

Alternatively, select InvestigationAgent as the Visual Studio startup project and run the corresponding launch profile.

### Expected investigation behaviour

Both incidents concern elevated Checkout Service latency in Production. They have deliberately different operational characteristics.

| Metric | INC-1001 | INC-1002 |
| --- | --- | --- |
| Checkout request duration (p95, ms) | 250 → 1,800 | 260 → 2,450 |
| Checkout error rate (%) | 0.2 → 2.3 | 0.3 → 3.5 |
| Maximum active database connections | 28 → 50 | 26 → 29 |
| Configured database connection limit | 50 → 50 | 50 → 50 |
| Database connection acquisition duration (p95, ms) | 12 → 1,400 | 11 → 14 |
| Database transaction duration (p95, ms) | 85 → 2,500 | 90 → 94 |
| Payment authorization duration (p95, ms) | 190 → 205 | 200 → 2,200 |
| Payment authorization timeout rate (%) | 0.1 → 0.1 | 0.1 → 3.2 |

Each pair represents the baseline value followed by the incident-window value.

For **INC-1001**, database connection pool saturation is a likely contributor to increased Checkout Service latency. Prolonged transactions warrant further investigation, but the underlying reason for those transactions is not established. Relevant knowledge includes the connection-pool and database transaction runbooks.

For **INC-1002**, payment dependency latency and authorization timeouts are likely contributors. Database indicators remain relatively stable. The payment dependency runbook is relevant, but the available evidence does not establish a payment provider outage.

Historical incidents may suggest diagnostic hypotheses; they do not prove that the same cause applies to the current incident.

### Agentic execution and context engineering

The exact sequence of tool calls is model-dependent. A representative investigation may proceed as follows:

1. Retrieve metrics and logs, potentially in parallel.
2. Use the operational evidence to formulate focused knowledge queries.
3. Execute independent searches concurrently where the model requests multiple independent tool calls.
4. Examine the results and retrieve additional knowledge if a specific question remains unresolved.
5. Produce an investigation report supported by current observations and retrieved references.

Unlike a fixed retrieval pipeline, the model can decide which searches are necessary and whether further retrieval is useful. The runtime does not impose a fixed sequence of knowledge searches.

The execution policy bounds the number of model invocations, tool calls and concurrent tool executions. The runtime requires successful retrieval of operational metrics, logs and knowledge before reporting a completed run. These checks establish execution coverage, not the truth of the model's conclusions.

The interaction history accumulates the incident request, model messages, tool calls and results. Scoped retrieval and limited result sets help constrain the context supplied to the model. This lab does not implement production-grade context compression, aggregate token-budget management or durable execution state.

Review the console trace for:

- Model invocations and tool-call batches.
- Search queries generated for each incident.
- Retrieval results and scope.
- The final investigation report and its source references.
- Run status, tool-call counts and reported model token usage.

## Evaluate the investigation

Evaluation is optional and is invoked after normal investigation execution.

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --investigate INC-1001 --evaluate
~~~

~~~powershell
dotnet run --project .\InvestigationAgent\InvestigationAgent.csproj --no-launch-profile -- --investigate INC-1002 --evaluate
~~~

Keep the normal investigation and evaluation launch profiles separate:

| Launch profile | Command-line arguments |
| --- | --- |
| InvestigateIncident1001 | `--investigate INC-1001` |
| InvestigateIncident1002 | `--investigate INC-1002` |
| EvaluateIncident1001 | `--investigate INC-1001 --evaluate` |
| EvaluateIncident1002 | `--investigate INC-1002 --evaluate` |

The evaluator inspects the actual tool execution results and performs lightweight deterministic assertions:

- The investigation completed.
- Knowledge retrieval succeeded.
- At least one of the expected incident-relevant documents was retrieved.
- Retrieved results respected the intended service and environment.

The evaluator also reports successful search calls, distinct documents and distinct chunks. When evaluation is explicitly requested, a failed evaluation sets a nonzero process exit code.

Compare the two investigation reports manually. In particular:

- Did the agent formulate different knowledge queries in response to different operational evidence?
- Did it decompose a complex information requirement into focused searches when useful?
- Did it perform iterative retrieval only where justified by an outstanding information gap?
- Are metric values, log trace identifiers and knowledge chunk references supported by the actual tool results?
- Does it clearly distinguish current observations, hypotheses and historical findings?
- Does it avoid unsupported root-cause claims?

The evaluator is specific to the two supplied incident fixtures. It does not assess the quality of every retrieved chunk, the accuracy of every citation or the semantic correctness of the final response. Comprehensive retrieval metrics, groundedness evaluation and model-based evaluation are addressed separately in the agent evaluation module.

## Troubleshooting

| Symptom | Suggested check |
| --- | --- |
| Model request fails with 401 or 403 | Check the Azure CLI identity, tenant, resource endpoint and model inference permissions. |
| Search index creation or upload fails | Check Entra authentication and the search service role assignments. Allow time for role assignment propagation. |
| Search returns no documents or index not found | Run KnowledgeIngestion and verify the search endpoint and index name in both applications. |
| Vector dimension mismatch | Check the configured dimension, embedding model deployment and index schema. Use compatible embeddings for ingestion and retrieval. |
| Semantic search fails | Verify that semantic ranking is enabled and that the index has the semantic configuration created by ingestion. |
| Incident or configuration file not found | Verify the solution-level LabData directory and the output-copy settings in the applicable project file. |
| Model returns an incomplete investigation | Inspect the execution trace, failed tool results and execution limits before changing the agent instructions or policy. |
| Evaluation fails | Inspect the actual retrieved document IDs and service/environment metadata, and review the corresponding search queries. |

## Scope and limitations

This implementation deliberately separates agent orchestration, model integration, operational data access, retrieval and ingestion.

The laboratory implementation focuses on the mechanics of context engineering and evidence-driven retrieval. It does not provide production-grade document ingestion and refresh, multi-tenant access control, comprehensive prompt-injection defenses, distributed tracing, durable execution or automated remediation. The simulated operational fixtures are read from local files.

Model inference, embedding generation and search operations consume cloud service capacity and may incur usage charges. If the resources were created solely for this exercise, remove them when they are no longer needed, or retain them deliberately for subsequent labs. Do not delete shared resources or deployments required by other exercises.

## Learning outcomes

After completing the lab, learners should be able to:

- Distinguish operational data access from knowledge ingestion and retrieval.
- Design a shared index contract without coupling the investigation runtime to provisioning.
- Explain the roles of document and query embeddings in vector search.
- Compare lexical, vector, hybrid and semantic retrieval.
- Apply explicit query rewriting, result scoping and reranking.
- Construct agent context incrementally through tool execution.
- Explain how query decomposition and iterative retrieval adapt to the available evidence.
- Distinguish deterministic execution and retrieval assertions from semantic evaluation of model-generated findings.

## Repository

The lab is part of the hands-on learning material for the **Agentic AI Engineering** course by **Tech Nuances™**.

Commit the solution, source code, simulated LabData, launch profiles and configuration templates. Replace environment-specific settings with placeholders before committing if they should not be publicly exposed. Do not commit credentials, access tokens, local IDE caches or build outputs.
