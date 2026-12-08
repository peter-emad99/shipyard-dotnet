using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Shipyard.Api.Infrastructure.Persistence.Configurations;

/// <summary>Stores enums as snake_case strings ("in_progress"), like the reference schema.</summary>
public sealed class SnakeCaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    v => JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()),
    v => Parse(v))
    where TEnum : struct, Enum
{
    private static TEnum Parse(string value) =>
        Enum.Parse<TEnum>(value.Replace("_", "", StringComparison.Ordinal), ignoreCase: true);
}
