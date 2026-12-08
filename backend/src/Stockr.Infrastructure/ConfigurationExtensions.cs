using Microsoft.Extensions.Configuration;

namespace Stockr.Infrastructure;

public static class ConfigurationExtensions
{
    /// <summary>
    /// Returns the config value, or null when it is missing OR blank. appsettings.json ships
    /// empty placeholders (e.g. "MarketStack": ""), and a plain `config[key] ?? envVar`
    /// would keep the empty string and never fall through to the environment variable.
    /// </summary>
    public static string? GetNonEmpty(this IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
