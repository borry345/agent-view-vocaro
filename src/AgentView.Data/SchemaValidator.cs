using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using Json.Schema;

namespace AgentView.Data;

/// <summary>The only place that calls JsonSchema.Net (F20). Validates data and save documents against the embedded schemas.</summary>
public static class SchemaValidator
{
    private static readonly ConcurrentDictionary<string, JsonSchema> Cache = new(StringComparer.Ordinal);

    /// <summary>Returns no issue when doc is valid, otherwise one DataIssue with the first error path (JSON pointer, root = "/").</summary>
    public static IReadOnlyList<DataIssue> Validate(string fileName, JsonNode doc)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (doc is null)
        {
            return new[] { new DataIssue(fileName, "/", null) };
        }

        JsonSchema schema = Cache.GetOrAdd(fileName, Build);
        using JsonDocument parsed = JsonDocument.Parse(doc.ToJsonString());
        EvaluationResults results = schema.Evaluate(parsed.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (results.IsValid)
        {
            return Array.Empty<DataIssue>();
        }

        return new[] { new DataIssue(fileName, FirstErrorPath(results), null) };
    }

    private static JsonSchema Build(string fileName)
    {
        string schemaName = DataFiles.SchemaNameOf(fileName);
        string text = DataFiles.ReadSchemaText(fileName);

        // A private registry per schema keeps repeated builds (tests, reloads) from colliding in the global registry.
        var options = new BuildOptions { SchemaRegistry = new SchemaRegistry() };
        return JsonSchema.FromText(text, options, new Uri("https://agentview.local/schemas/" + schemaName));
    }

    private static string FirstErrorPath(EvaluationResults results)
    {
        string? path = null;
        if (results.Details is not null)
        {
            foreach (EvaluationResults detail in results.Details)
            {
                if (!detail.IsValid && detail.Errors is not null && detail.Errors.Count > 0)
                {
                    path = detail.InstanceLocation.ToString();
                    break;
                }
            }
        }

        path ??= results.InstanceLocation.ToString();
        return string.IsNullOrEmpty(path) ? "/" : path;
    }
}
