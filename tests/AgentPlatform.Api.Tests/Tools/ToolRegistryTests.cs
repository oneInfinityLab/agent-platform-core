using System.Text.Json;
using AgentPlatform.Api.Tools;
using Xunit;

namespace AgentPlatform.Api.Tests.Tools;

public sealed class ToolRegistryTests
{
    [Fact]
    public void Constructor_ClonesSchemaAndExposesRegisteredMetadata()
    {
        var definition = CreateDefinition();
        var registry = new ToolRegistry(new[] { definition });

        Assert.Single(registry.Definitions);
        Assert.Equal("search", registry.Definitions.Single().Id);
        Assert.Equal("search:read", registry.Definitions.Single().RequiredPermission);
    }

    [Fact]
    public void Constructor_RejectsDuplicateToolIdentifiers()
    {
        var definition = CreateDefinition();

        var error = Assert.Throws<ArgumentException>(
            () => new ToolRegistry(new[] { definition, definition }));

        Assert.Contains("already registered", error.Message);
    }

    [Fact]
    public void Constructor_RejectsSchemaThatAllowsUndeclaredProperties()
    {
        var definition = CreateDefinition(
            """{"type":"object","properties":{},"additionalProperties":true}""");

        var error = Assert.Throws<ArgumentException>(
            () => new ToolRegistry(new[] { definition }));

        Assert.Contains("additionalProperties", error.Message);
    }

    [Fact]
    public void ValidateArguments_AcceptsValidArguments()
    {
        var registry = new ToolRegistry(new[] { CreateDefinition() });
        using var arguments = JsonDocument.Parse("""{"query":"pricing"}""");

        var errors = registry.ValidateArguments("search", arguments.RootElement);

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateArguments_RejectsMissingRequiredUnknownAndInvalidArguments()
    {
        var registry = new ToolRegistry(new[] { CreateDefinition() });
        using var missing = JsonDocument.Parse("""{}""");
        using var invalid = JsonDocument.Parse("""{"query":"","extra":true}""");

        var missingErrors = registry.ValidateArguments("search", missing.RootElement);
        var invalidErrors = registry.ValidateArguments("search", invalid.RootElement);

        Assert.Contains(missingErrors, error => error.Contains("Required argument 'query' is missing."));
        Assert.Contains(invalidErrors, error => error.Contains("Unknown argument 'extra'."));
        Assert.Contains(invalidErrors, error => error.Contains("shorter than minLength"));
    }

    [Fact]
    public void ValidateArguments_RejectsOversizedPayloadAndUnknownTool()
    {
        var registry = new ToolRegistry(new[] { CreateDefinition(maxInputBytes: 8) });
        using var arguments = JsonDocument.Parse("""{"query":"long query"}""");

        var errors = registry.ValidateArguments("search", arguments.RootElement);

        Assert.Contains(errors, error => error.Contains("maximum input size"));
        Assert.Throws<KeyNotFoundException>(
            () => registry.ValidateArguments("missing", arguments.RootElement));
    }

    [Fact]
    public void ValidateArguments_RejectsWrongTypesAndOutOfRangeValues()
    {
        var definition = CreateDefinition(
            """{"type":"object","properties":{"count":{"type":"integer","minimum":1,"maximum":5}},"required":["count"],"additionalProperties":false}""");
        var registry = new ToolRegistry(new[] { definition });
        using var wrongType = JsonDocument.Parse("""{"count":"3"}""");
        using var outOfRange = JsonDocument.Parse("""{"count":6}""");

        var wrongTypeErrors = registry.ValidateArguments("search", wrongType.RootElement);
        var rangeErrors = registry.ValidateArguments("search", outOfRange.RootElement);

        Assert.Contains(wrongTypeErrors, error => error.Contains("must be of type 'integer'"));
        Assert.Contains(rangeErrors, error => error.Contains("exceeds maximum"));
    }

    [Fact]
    public void Constructor_RejectsDuplicateSchemaProperties()
    {
        var definition = CreateDefinition(
            """{"type":"object","properties":{"query":{"type":"string"},"query":{"type":"string"}},"additionalProperties":false}""");

        var error = Assert.Throws<ArgumentException>(
            () => new ToolRegistry(new[] { definition }));

        Assert.Contains("property names must be unique", error.Message);
    }

    [Fact]
    public void ValidateArguments_RejectsDuplicateArgumentsAndOversizedArrays()
    {
        var definition = CreateDefinition(
            """{"type":"object","properties":{"labels":{"type":"array","items":{"type":"string"},"maxItems":2}},"additionalProperties":false}""");
        var registry = new ToolRegistry(new[] { definition });
        using var duplicate = JsonDocument.Parse("""{"labels":[],"labels":[]}""");
        using var oversized = JsonDocument.Parse("""{"labels":["one","two","three"]}""");

        var duplicateErrors = registry.ValidateArguments("search", duplicate.RootElement);
        var arrayErrors = registry.ValidateArguments("search", oversized.RootElement);

        Assert.Contains(duplicateErrors, error => error.Contains("is repeated"));
        Assert.Contains(arrayErrors, error => error.Contains("exceeds maxItems"));
    }

    [Fact]
    public void ValidateArguments_RejectsInvalidSchemaMetadataAndArrayItemTypes()
    {
        var malformedSchema = CreateDefinition(
            """{"type":"object","description":12,"properties":{},"additionalProperties":false}""");
        var metadataError = Assert.Throws<ArgumentException>(
            () => new ToolRegistry(new[] { malformedSchema }));
        var arrayDefinition = CreateDefinition(
            """{"type":"object","properties":{"labels":{"type":"array","items":{"type":"string"},"maxItems":2}},"additionalProperties":false}""");
        var registry = new ToolRegistry(new[] { arrayDefinition });
        using var arguments = JsonDocument.Parse("""{"labels":[1]}""");

        var errors = registry.ValidateArguments("search", arguments.RootElement);

        Assert.Contains("must be a string", metadataError.Message);
        Assert.Contains(errors, error => error.Contains("must be of type 'string'"));
    }

    private static ToolDefinition CreateDefinition(string? schema = null, int maxInputBytes = 256)
    {
        using var document = JsonDocument.Parse(schema ??
            """{"type":"object","properties":{"query":{"type":"string","minLength":1,"maxLength":80}},"required":["query"],"additionalProperties":false}""");

        return new ToolDefinition(
            "search",
            "1.0",
            "Search synthetic local data.",
            document.RootElement.Clone(),
            "search:read",
            ToolSideEffect.ReadOnly,
            TimeSpan.FromSeconds(5),
            maxInputBytes,
            1_024);
    }
}