using System.Text.Json;

namespace AgentPlatform.Api.Tools;

internal static class ToolDefinitionValidator
{
    private static readonly HashSet<string> RootKeywords = new(StringComparer.Ordinal)
    {
        "$schema", "title", "description", "type", "properties", "required", "additionalProperties"
    };

    private static readonly HashSet<string> PropertyKeywords = new(StringComparer.Ordinal)
    {
        "title", "description", "type", "minLength", "maxLength", "minimum", "maximum", "items", "maxItems"
    };

    private static readonly HashSet<string> ScalarTypes = new(StringComparer.Ordinal)
    {
        "string", "integer", "number", "boolean"
    };

    public static void Validate(ToolDefinition definition)
    {
        ValidateText(definition.Id, nameof(definition.Id), 64);
        if (!IsValidId(definition.Id))
        {
            throw new ArgumentException("Tool identifiers must start with a lowercase letter and contain only lowercase letters, digits, '.', '_' or '-'.", nameof(definition.Id));
        }

        ValidateText(definition.Version, nameof(definition.Version), 32);
        ValidateText(definition.Purpose, nameof(definition.Purpose), 512);
        ValidateText(definition.RequiredPermission, nameof(definition.RequiredPermission), 128);

        if (!Enum.IsDefined(definition.SideEffect))
        {
            throw new ArgumentException("The tool side-effect classification is not supported.", nameof(definition.SideEffect));
        }

        if (definition.Timeout <= TimeSpan.Zero || definition.Timeout > TimeSpan.FromMinutes(2))
        {
            throw new ArgumentOutOfRangeException(nameof(definition.Timeout), "Tool timeouts must be greater than zero and no more than two minutes.");
        }

        ValidateBound(definition.MaxInputBytes, nameof(definition.MaxInputBytes));
        ValidateBound(definition.MaxOutputBytes, nameof(definition.MaxOutputBytes));
        ValidateSchema(definition.InputSchema);
    }

    private static void ValidateText(string? value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw new ArgumentException($"The value must contain 1 to {maxLength} characters.", parameterName);
        }
    }

    private static bool IsValidId(string id)
    {
        if (id.Length == 0 || id[0] is < 'a' or > 'z')
        {
            return false;
        }

        return id.All(character =>
            character is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-');
    }

    private static void ValidateBound(int value, string parameterName)
    {
        if (value is < 1 or > 65_536)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Tool payload bounds must be between 1 byte and 65,536 bytes.");
        }
    }

    private static void ValidateSchema(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("The input schema must be a JSON object.", nameof(ToolDefinition.InputSchema));
        }

        RejectUnknownKeywords(schema, RootKeywords);
        ValidateStringMetadata(schema);
        if (!schema.TryGetProperty("type", out var rootType) ||
            rootType.ValueKind != JsonValueKind.String ||
            rootType.GetString() != "object")
        {
            throw new ArgumentException("The input schema root type must be 'object'.", nameof(ToolDefinition.InputSchema));
        }

        if (!schema.TryGetProperty("additionalProperties", out var additionalProperties) ||
            additionalProperties.ValueKind != JsonValueKind.False)
        {
            throw new ArgumentException("The input schema must set 'additionalProperties' to false.", nameof(ToolDefinition.InputSchema));
        }

        if (!schema.TryGetProperty("properties", out var properties) ||
            properties.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("The input schema must define an object-valued 'properties' field.", nameof(ToolDefinition.InputSchema));
        }

        var propertyNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in properties.EnumerateObject())
        {
            if (!propertyNames.Add(property.Name))
            {
                throw new ArgumentException("Input schema property names must be unique.", nameof(ToolDefinition.InputSchema));
            }

            ValidatePropertySchema(property.Value, property.Name);
        }

        if (schema.TryGetProperty("required", out var required))
        {
            if (required.ValueKind != JsonValueKind.Array)
            {
                throw new ArgumentException("The input schema 'required' field must be an array.", nameof(ToolDefinition.InputSchema));
            }

            var requiredNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in required.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    throw new ArgumentException("Every required property name must be a string.", nameof(ToolDefinition.InputSchema));
                }

                var name = item.GetString()!;
                if (!requiredNames.Add(name) || !properties.TryGetProperty(name, out _))
                {
                    throw new ArgumentException("Required property names must be unique and declared in 'properties'.", nameof(ToolDefinition.InputSchema));
                }
            }
        }
    }

    private static void ValidatePropertySchema(JsonElement schema, string propertyName)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException($"Schema for '{propertyName}' must be an object.", nameof(ToolDefinition.InputSchema));
        }

        RejectUnknownKeywords(schema, PropertyKeywords);
        ValidateStringMetadata(schema);
        if (!schema.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"Schema for '{propertyName}' must declare a supported type.", nameof(ToolDefinition.InputSchema));
        }

        var type = typeElement.GetString()!;
        if (type == "array")
        {
            ValidateArraySchema(schema, propertyName);
            return;
        }

        if (!ScalarTypes.Contains(type))
        {
            throw new ArgumentException($"Schema for '{propertyName}' uses an unsupported type.", nameof(ToolDefinition.InputSchema));
        }

        ValidateOptionalInteger(schema, "minLength", propertyName, 0, 8_192, type == "string");
        ValidateOptionalInteger(schema, "maxLength", propertyName, 0, 8_192, type == "string");
        ValidateOptionalNumber(schema, "minimum", propertyName, type is "integer" or "number");
        ValidateOptionalNumber(schema, "maximum", propertyName, type is "integer" or "number");

        if (schema.TryGetProperty("minLength", out var minLength) &&
            schema.TryGetProperty("maxLength", out var maxLength) &&
            minLength.GetInt32() > maxLength.GetInt32())
        {
            throw new ArgumentException($"Schema for '{propertyName}' has minLength greater than maxLength.", nameof(ToolDefinition.InputSchema));
        }

        if (schema.TryGetProperty("minimum", out var minimum) &&
            schema.TryGetProperty("maximum", out var maximum) &&
            minimum.GetDouble() > maximum.GetDouble())
        {
            throw new ArgumentException($"Schema for '{propertyName}' has minimum greater than maximum.", nameof(ToolDefinition.InputSchema));
        }

        if (schema.TryGetProperty("items", out _) || schema.TryGetProperty("maxItems", out _))
        {
            throw new ArgumentException($"Non-array schema for '{propertyName}' cannot define array constraints.", nameof(ToolDefinition.InputSchema));
        }
    }

    private static void ValidateArraySchema(JsonElement schema, string propertyName)
    {
        if (!schema.TryGetProperty("items", out var items) ||
            items.ValueKind != JsonValueKind.Object ||
            items.EnumerateObject().Any(item => item.Name != "type" && item.Name != "description") ||
            !items.TryGetProperty("type", out var itemType) ||
            itemType.ValueKind != JsonValueKind.String ||
            !ScalarTypes.Contains(itemType.GetString()!))
        {
            throw new ArgumentException($"Array schema for '{propertyName}' must declare a supported scalar item type.", nameof(ToolDefinition.InputSchema));
        }

        ValidateStringMetadata(items);

        if (!schema.TryGetProperty("maxItems", out var maxItems) ||
            maxItems.ValueKind != JsonValueKind.Number ||
            !maxItems.TryGetInt32(out var maxItemsValue) ||
            maxItemsValue is < 0 or > 1_024)
        {
            throw new ArgumentException($"Array schema for '{propertyName}' must set maxItems between 0 and 1,024.", nameof(ToolDefinition.InputSchema));
        }

        if (schema.TryGetProperty("minLength", out _) ||
            schema.TryGetProperty("maxLength", out _) ||
            schema.TryGetProperty("minimum", out _) ||
            schema.TryGetProperty("maximum", out _))
        {
            throw new ArgumentException($"Array schema for '{propertyName}' cannot define scalar constraints.", nameof(ToolDefinition.InputSchema));
        }
    }

    private static void ValidateOptionalInteger(
        JsonElement schema,
        string keyword,
        string propertyName,
        int minimum,
        int maximum,
        bool allowed)
    {
        if (!schema.TryGetProperty(keyword, out var value))
        {
            return;
        }

        if (!allowed ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var integer) ||
            integer < minimum ||
            integer > maximum)
        {
            throw new ArgumentException($"Schema keyword '{keyword}' is invalid for '{propertyName}'.", nameof(ToolDefinition.InputSchema));
        }
    }

    private static void ValidateOptionalNumber(
        JsonElement schema,
        string keyword,
        string propertyName,
        bool allowed)
    {
        if (!schema.TryGetProperty(keyword, out var value))
        {
            return;
        }

        if (!allowed ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var number) ||
            !double.IsFinite(number))
        {
            throw new ArgumentException($"Schema keyword '{keyword}' is invalid for '{propertyName}'.", nameof(ToolDefinition.InputSchema));
        }
    }

    private static void ValidateStringMetadata(JsonElement schema)
    {
        foreach (var keyword in new[] { "$schema", "title", "description" })
        {
            if (schema.TryGetProperty(keyword, out var value) && value.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException($"Schema keyword '{keyword}' must be a string.", nameof(ToolDefinition.InputSchema));
            }
        }
    }

    private static void RejectUnknownKeywords(JsonElement schema, HashSet<string> supportedKeywords)
    {
        var seenKeywords = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in schema.EnumerateObject())
        {
            if (!seenKeywords.Add(property.Name))
            {
                throw new ArgumentException($"JSON Schema keyword '{property.Name}' must not be repeated.", nameof(ToolDefinition.InputSchema));
            }

            if (!supportedKeywords.Contains(property.Name))
            {
                throw new ArgumentException($"Unsupported JSON Schema keyword '{property.Name}'.", nameof(ToolDefinition.InputSchema));
            }
        }
    }
}

internal static class ToolArgumentValidator
{
    public static IReadOnlyList<string> Validate(JsonElement arguments, JsonElement schema)
    {
        var errors = new List<string>();
        if (arguments.ValueKind != JsonValueKind.Object)
        {
            return new[] { "Arguments must be a JSON object." };
        }

        var properties = schema.GetProperty("properties");
        var propertySchemas = properties.EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);

        var seenArguments = new HashSet<string>(StringComparer.Ordinal);
        foreach (var argument in arguments.EnumerateObject())
        {
            if (!seenArguments.Add(argument.Name))
            {
                errors.Add($"Argument '{argument.Name}' is repeated.");
                continue;
            }

            if (!propertySchemas.TryGetValue(argument.Name, out var propertySchema))
            {
                errors.Add($"Unknown argument '{argument.Name}'.");
                continue;
            }

            ValidateValue(argument.Value, propertySchema, argument.Name, errors);
        }

        if (schema.TryGetProperty("required", out var required))
        {
            foreach (var item in required.EnumerateArray())
            {
                var name = item.GetString()!;
                if (!arguments.TryGetProperty(name, out _))
                {
                    errors.Add($"Required argument '{name}' is missing.");
                }
            }
        }

        return errors.AsReadOnly();
    }

    private static void ValidateValue(
        JsonElement value,
        JsonElement schema,
        string path,
        ICollection<string> errors)
    {
        var type = schema.GetProperty("type").GetString();
        var valid = type switch
        {
            "string" => value.ValueKind == JsonValueKind.String,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            "number" => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "array" => value.ValueKind == JsonValueKind.Array,
            _ => false
        };

        if (!valid)
        {
            errors.Add($"Argument '{path}' must be of type '{type}'.");
            return;
        }

        if (type == "string")
        {
            var length = value.GetString()!.Length;
            if (schema.TryGetProperty("minLength", out var minLength) && length < minLength.GetInt32())
            {
                errors.Add($"Argument '{path}' is shorter than minLength.");
            }

            if (schema.TryGetProperty("maxLength", out var maxLength) && length > maxLength.GetInt32())
            {
                errors.Add($"Argument '{path}' exceeds maxLength.");
            }
        }
        else if (type is "integer" or "number")
        {
            var number = value.GetDouble();
            if (schema.TryGetProperty("minimum", out var minimum) && number < minimum.GetDouble())
            {
                errors.Add($"Argument '{path}' is below minimum.");
            }

            if (schema.TryGetProperty("maximum", out var maximum) && number > maximum.GetDouble())
            {
                errors.Add($"Argument '{path}' exceeds maximum.");
            }
        }
        else if (type == "array")
        {
            var maxItems = schema.GetProperty("maxItems").GetInt32();
            var itemType = schema.GetProperty("items").GetProperty("type").GetString()!;

            if (value.GetArrayLength() > maxItems)
            {
                errors.Add($"Argument '{path}' exceeds maxItems.");
            }

            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                var itemIsValid = itemType switch
                {
                    "string" => item.ValueKind == JsonValueKind.String,
                    "integer" => item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out _),
                    "number" => item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out var itemNumber) && double.IsFinite(itemNumber),
                    "boolean" => item.ValueKind is JsonValueKind.True or JsonValueKind.False,
                    _ => false
                };

                if (!itemIsValid)
                {
                    errors.Add($"Argument '{path}[{index}]' must be of type '{itemType}'.");
                }

                index++;
            }
        }
    }
}