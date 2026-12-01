using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
namespace FarmConnect.Services;

public record ConfigRow(string Key, bool Required, bool Present, string Source);

public static class ConfigInspector
{
    public static string SourceOf(IConfiguration cfg, string key)
    {
        if (cfg is not IConfigurationRoot root) return "Unknown";
        foreach (var p in root.Providers.Reverse())
        {
            if (!p.TryGet(key, out var v) || string.IsNullOrEmpty(v)) continue;   // the value itself is never read out or shown
            return p switch
            {
                EnvironmentVariablesConfigurationProvider => "Environment variable",
                CommandLineConfigurationProvider => "Command line",
                JsonConfigurationProvider j => (j.Source.Path ?? "").Contains("secrets", StringComparison.OrdinalIgnoreCase) ? "User secrets" : "Settings file (" + Path.GetFileName(j.Source.Path) + ")",
                _ => p.GetType().Name
            };
        }
        return "Not set";
    }

    public static List<ConfigRow> Check(IConfiguration cfg, bool isDev)
    {
        ConfigRow R(string key, bool req) { var s = SourceOf(cfg, key); return new ConfigRow(key, req, s != "Not set", s); }
        return new List<ConfigRow> { R("ConnectionStrings:Default", true), R("Seed:AdminPassword", !isDev), R("Redis:Configuration", false), R("Features:Bidding:Enabled", false) };
    }
}