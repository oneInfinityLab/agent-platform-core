using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;

namespace AgentPlatform.Api.Tools;

/// <summary>
/// Immutable allowlist of tool metadata. Listing or validating a tool does not invoke it or grant execution permission.
/// </summary>
public sealed class ToolRegistry
{
    private readonly IReadOnlyDictionary<string, ToolDefinition> definitions;

    public ToolRegistry(IEnumerable<ToolDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        var entries = new Dictionary<string, ToolDefinition>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            ToolDefinitionValidator.Validate(definition);

            if (!entries.TryAdd(definition.Id, definition with { InputSchema = definition.InputSchema.Clone() }))
            {
                throw new ArgumentException($"A tool with identifier '{definition.Id}' is already registered.", nameof(definitions));
            }
        }

        this.definitions = new ReadOnlyDictionary<string, ToolDefinition>(entries);
    }

    public IReadOnlyCollection<ToolDefinition> Definitions => Array.AsReadOnly(definitions.Values.ToArray());

    public bool TryGetDefinition(string id, out ToolDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return definitions.TryGetValue(id, out definition);
    }

    public IReadOnlyList<string> ValidateArguments(string id, JsonElement arguments)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!definitions.TryGetValue(id, out var definition))
        {
            throw new KeyNotFoundException($"Tool '{id}' is not registered.");
        }

        string rawArguments;
        try
        {
            rawArguments = arguments.GetRawText();
        }
        catch (InvalidOperationException)
        {
            return new[] { "Arguments must be a defined JSON value." };
        }

        if (Encoding.UTF8.GetByteCount(rawArguments) > definition.MaxInputBytes)
        {
            return new[] { "Arguments exceed the tool's maximum input size." };
        }

        return ToolArgumentValidator.Validate(arguments, definition.InputSchema);
    }
}