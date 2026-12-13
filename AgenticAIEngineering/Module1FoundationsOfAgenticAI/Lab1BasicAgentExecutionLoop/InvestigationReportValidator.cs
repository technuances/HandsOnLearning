using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    public static class InvestigationReportValidator
    {
        public static string? Validate(
            JsonElement report,
            IReadOnlyDictionary<string, JsonElement> evidence)
        {
            if (report.ValueKind != JsonValueKind.Object)
            {
                return "The report must be a JSON object.";
            }

            if (!HasText(report, "incident_summary"))
            {
                return "Incident summary is missing.";
            }

            if (!report.TryGetProperty("observed_facts", out var facts) ||
                facts.ValueKind != JsonValueKind.Array)
            {
                return "Observed facts must be an array.";
            }

            // Every factual observation must reference evidence
            // actually collected during this execution.
            foreach (var fact in facts.EnumerateArray())
            {
                if (!ValidateClaim(fact, evidence, 1))
                {
                    return "An observed fact has invalid or missing evidence.";
                }
            }

            if (!report.TryGetProperty(
                    "leading_hypothesis", out var hypothesis))
            {
                return "Leading hypothesis is missing.";
            }

            // Null is valid when the investigation cannot establish
            // a sufficiently supported hypothesis.
            if (hypothesis.ValueKind != JsonValueKind.Null)
            {
                if (!ValidateClaim(hypothesis, evidence, 2))
                {
                    return "The leading hypothesis must reference at least "
                        + "two distinct collected evidence sources.";
                }

                if (facts.GetArrayLength() == 0)
                {
                    return "A hypothesis requires supporting observations.";
                }
            }

            if (!HasStringArray(report, "recommended_actions", true))
            {
                return "Recommended actions are missing or invalid.";
            }

            if (!HasStringArray(report, "remaining_uncertainties", true))
            {
                return "Remaining uncertainties are missing or invalid.";
            }

            // Null indicates that basic validation succeeded.
            return null;
        }

        private static bool ValidateClaim(
            JsonElement claim,
            IReadOnlyDictionary<string, JsonElement> evidence,
            int minimumEvidenceCount)
        {
            if (!HasText(claim, "statement"))
            {
                return false;
            }

            if (!claim.TryGetProperty("evidence_ids", out var ids) ||
                ids.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var distinctIds = new HashSet<string>(
                StringComparer.Ordinal);

            foreach (var item in ids.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                string? id = item.GetString();

                if (string.IsNullOrWhiteSpace(id) ||
                    !evidence.ContainsKey(id))
                {
                    return false;
                }

                distinctIds.Add(id);
            }

            return distinctIds.Count >= minimumEvidenceCount;
        }

        private static bool HasText(
            JsonElement element,
            string propertyName)
        {
            return element.ValueKind == JsonValueKind.Object &&
                element.TryGetProperty(propertyName, out var value) &&
                value.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(value.GetString());
        }

        private static bool HasStringArray(
            JsonElement element,
            string propertyName,
            bool requireItems)
        {
            return element.TryGetProperty(propertyName, out var value) &&
                value.ValueKind == JsonValueKind.Array &&
                (!requireItems || value.GetArrayLength() > 0) &&
                value.EnumerateArray().All(item =>
                    item.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(item.GetString()));
        }
    }
}