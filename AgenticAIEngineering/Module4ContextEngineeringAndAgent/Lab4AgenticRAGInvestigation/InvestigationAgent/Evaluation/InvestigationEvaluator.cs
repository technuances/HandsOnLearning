// Design notes:
// Unlike the previous lab, where we could test whether an onboarding operation had succeeded, evaluating an investigation agent involves more than checking its execution status.

//An agent may successfully complete its execution and still arrive at an unsupported conclusion.

//We should therefore evaluate three aspects independently:
// Evaluation dimension	    What we want to establish
// Execution correctness	    Did the runtime complete within its execution boundaries and retrieve the required information?
// Retrieval correctness	    Did the agent retrieve relevant knowledge within the intended service and environment?
// Investigation quality	    Are its findings supported by the retrieved evidence?

// We'll introduce lightweight automated checks for the first two dimensions and manually evaluate the third. A comprehensive agent evaluation framework belongs in our later module on evaluation and testing.

// We intentionally do not prescribe:
//  -The exact number of model invocations.
//  - The exact number of search queries.
//  - The order in which documents must be retrieved.
//  - The wording of the final investigation report.
//  Such assertions would make our evaluation unnecessarily dependent on a particular model's behaviour.

//We are evaluating the outcome while allowing the agent flexibility in how it achieves that outcome.
using System.Text.Json;
using InvestigationAgent.Runtime;

namespace InvestigationAgent.Evaluation
{
    /// <summary>
    /// Evaluates investigation execution and retrieval behaviour
    /// against known incident fixtures.
    /// Does not evaluate the semantic correctness of model-generated findings.
    /// </summary>
    public static class InvestigationEvaluator
    {
        public static bool Evaluate(
            string incidentId,
            AgentRunResult result)
        {
            Console.WriteLine();
            Console.WriteLine("Investigation Evaluation");
            Console.WriteLine("------------------------");

            var relevantDocuments = incidentId switch
            {
                "INC-1001" => new[]
                {
                    "RUNBOOK-DB-001",
                    "RUNBOOK-DB-002"
                },

                "INC-1002" => new[]
                {
                    "RUNBOOK-PAY-001"
                },

                _ => Array.Empty<string>()
            };

            if (relevantDocuments.Length == 0)
            {
                Console.WriteLine(
                    "No evaluation fixture exists for this incident.");

                return false;
            }

            // Evaluate actual retrieval results rather than relying
            // on the model's description of what it retrieved.
            var retrievedDocuments = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var retrievedChunks = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var searchExecutions = result.ToolExecutions
                .Where(execution =>
                    execution.Call.ToolName == "search_knowledge" &&
                    !execution.Result.IsError)
                .ToArray();

            bool scopeRespected = searchExecutions.Length > 0;

            foreach (var execution in searchExecutions)
            {
                using var document = JsonDocument.Parse(
                    execution.Result.Content);

                var results = document.RootElement
                    .GetProperty("results");

                foreach (var item in results.EnumerateArray())
                {
                    retrievedDocuments.Add(
                        item.GetProperty("documentId").GetString()!);

                    retrievedChunks.Add(
                        item.GetProperty("chunkId").GetString()!);

                    scopeRespected &=
                        item.GetProperty("service").GetString()
                            == "CheckoutService" &&
                        item.GetProperty("environment").GetString()
                            == "Production";
                }
            }

            bool executionCompleted =
                result.Status == AgentRunStatus.Completed;

            bool relevantKnowledgeRetrieved =
                relevantDocuments.Any(retrievedDocuments.Contains);

            PrintCheck(
                executionCompleted,
                "Investigation execution completed");

            PrintCheck(
                searchExecutions.Length > 0,
                "Knowledge retrieval performed successfully");

            PrintCheck(
                relevantKnowledgeRetrieved,
                "Incident-relevant knowledge retrieved");

            PrintCheck(
                scopeRespected,
                "Knowledge retrieval scope respected");

            Console.WriteLine();
            Console.WriteLine("Retrieval statistics:");
            Console.WriteLine(
                $"Successful searches: {searchExecutions.Length}");

            Console.WriteLine(
                $"Unique documents: {retrievedDocuments.Count}");

            Console.WriteLine(
                $"Unique chunks: {retrievedChunks.Count}");

            Console.WriteLine();
            Console.WriteLine("Retrieved documents:");

            foreach (string documentId in retrievedDocuments.Order())
            {
                Console.WriteLine($"  {documentId}");
            }

            return executionCompleted &&
                   searchExecutions.Length > 0 &&
                   relevantKnowledgeRetrieved &&
                   scopeRespected;
        }

        private static void PrintCheck(
            bool passed,
            string description)
        {
            Console.WriteLine(
                $"[{(passed ? "PASS" : "FAIL")}] {description}");
        }
    }
}