using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CodeSnippets;

// --- Strongly-typed options class with validation attributes ---
// This is the idiomatic upgrade over reading raw IConfiguration["..."] strings:
// settings become a typed object, validated once, injected where needed.
public class WeatherApiOptions
{
    public const string SectionName = "WeatherApi";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Required]
    public string ApiKey { get; set; } = string.Empty;

    [Range(1, 60)]
    public int TimeoutSeconds { get; set; }
}

public static class OptionsPatternExample
{
    public static void Run()
    {
        Console.WriteLine("\n=== Options Pattern in C# ===\n");

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        // 1. Register options against a config section, with validation.
        //    In a real app you'd add .ValidateOnStart() so a bad config fails
        //    fast at startup instead of on first use. Without a Host that hook
        //    isn't wired up, so here validation runs lazily on first .Value access.
        var services = new ServiceCollection();
        services.AddOptions<WeatherApiOptions>()
            .Bind(configuration.GetSection(WeatherApiOptions.SectionName))
            .ValidateDataAnnotations();

        using var provider = services.BuildServiceProvider();

        // 2. IOptions<T> — singleton, computed once, never reloads. The default
        //    choice for settings that don't change during the app's lifetime.
        Console.WriteLine("-- IOptions<T> (singleton, no reload) --");
        var options = provider.GetRequiredService<IOptions<WeatherApiOptions>>().Value;
        Console.WriteLine($"  BaseUrl:        {options.BaseUrl}");
        Console.WriteLine($"  ApiKey:         {Mask(options.ApiKey)}");
        Console.WriteLine($"  TimeoutSeconds: {options.TimeoutSeconds}");

        // 3. IOptionsSnapshot<T> — scoped, recomputed once per scope/request.
        //    Use it in web apps when config can change between requests.
        Console.WriteLine("\n-- IOptionsSnapshot<T> (scoped, per-request) --");
        using (var scope = provider.CreateScope())
        {
            var snapshot = scope.ServiceProvider
                .GetRequiredService<IOptionsSnapshot<WeatherApiOptions>>().Value;
            Console.WriteLine($"  Resolved inside a scope: {snapshot.BaseUrl}");
        }

        // 4. IOptionsMonitor<T> — singleton that supports live reload + change
        //    notifications. Use it in long-lived singletons / background services.
        Console.WriteLine("\n-- IOptionsMonitor<T> (singleton, live reload + notifications) --");
        var monitor = provider.GetRequiredService<IOptionsMonitor<WeatherApiOptions>>();
        Console.WriteLine($"  CurrentValue.BaseUrl: {monitor.CurrentValue.BaseUrl}");

        // 5. Validation in action — bind deliberately bad config and watch it fail.
        Console.WriteLine("\n-- Validation: invalid config is rejected --");
        DemonstrateValidationFailure();
    }

    private static void DemonstrateValidationFailure()
    {
        var badConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WeatherApi:BaseUrl"] = "not-a-url",
                ["WeatherApi:ApiKey"] = "",          // [Required] violated
                ["WeatherApi:TimeoutSeconds"] = "999" // out of [Range(1,60)]
            })
            .Build();

        var services = new ServiceCollection();
        services.AddOptions<WeatherApiOptions>()
            .Bind(badConfig.GetSection(WeatherApiOptions.SectionName))
            .ValidateDataAnnotations();

        using var provider = services.BuildServiceProvider();

        try
        {
            // Accessing .Value triggers validation.
            _ = provider.GetRequiredService<IOptions<WeatherApiOptions>>().Value;
        }
        catch (OptionsValidationException ex)
        {
            Console.WriteLine("  OptionsValidationException caught:");
            foreach (var failure in ex.Failures)
                Console.WriteLine($"    - {failure}");
        }
    }

    private static string Mask(string secret) =>
        secret.Length <= 4 ? "****" : $"{secret[..2]}****{secret[^2..]}";
}
