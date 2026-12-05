using System.Text.Json;

namespace AgentPlatform.Api.Tools;

public static class ToolRegistryFactory
{
    public static ToolRegistry CreateLocalReadOnlyRegistry()
    {
        using var schema = JsonDocument.Parse("""{"type":"object","properties":{"query":{"type":"string","minLength":1,"maxLength":80}},"required":["query"],"additionalProperties":false}""");
        return new ToolRegistry(new[]
        {
            new ToolDefinition("catalog.search", "1.0", "Search the synthetic, read-only platform capability catalog.", schema.RootElement, "agent:respond", ToolSideEffect.ReadOnly, TimeSpan.FromSeconds(2), 512, 4096)
        });
    }
}
