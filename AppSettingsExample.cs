using Microsoft.Extensions.Configuration;

namespace CodeSnippets;

// --- Strongly-typed settings classes (Options pattern) ---
public class AppSettings
{
    public string ApplicationName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public int MaxRetries { get; set; }
}

public class DatabaseSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public int CommandTimeout { get; set; }
    public bool EnableDetailedErrors { get; set; }
}

public class EmailSettings
{
    public string SmtpServer { get; set; } = string.Empty;
    public int Port { get; set; }
    public string SenderAddress { get; set; } = string.Empty;
}

public static class AppSettingsExample
{
    public static void Run()
    {
        Console.WriteLine("=== AppSettings Configuration in C# ===\n");

        // 1. Build configuration from JSON files + environment variables
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        Console.WriteLine($"Environment: {environment}\n");

        // 2. Read individual values directly
        Console.WriteLine("-- Reading individual values --");
        var appName = configuration["AppSettings:ApplicationName"];
        var logLevel = configuration["Logging:LogLevel:Default"];
        Console.WriteLine($"App Name: {appName}");
        Console.WriteLine($"Log Level: {logLevel}");

        // 3. Bind a full section to a strongly-typed class
        Console.WriteLine("\n-- Binding to strongly-typed classes --");

        var appSettings = configuration.GetSection("AppSettings").Get<AppSettings>()!;
        Console.WriteLine($"App: {appSettings.ApplicationName} v{appSettings.Version}");
        Console.WriteLine($"Max Retries: {appSettings.MaxRetries}");

        var dbSettings = configuration.GetSection("Database").Get<DatabaseSettings>()!;
        Console.WriteLine($"Connection: {dbSettings.ConnectionString}");
        Console.WriteLine($"Timeout: {dbSettings.CommandTimeout}s");
        Console.WriteLine($"Detailed Errors: {dbSettings.EnableDetailedErrors}");

        // 4. Bind nested sections
        Console.WriteLine("\n-- Binding nested sections --");

        var emailSettings = configuration.GetSection("Notifications:Email").Get<EmailSettings>()!;
        Console.WriteLine($"SMTP: {emailSettings.SmtpServer}:{emailSettings.Port}");
        Console.WriteLine($"Sender: {emailSettings.SenderAddress}");

        var enablePush = configuration.GetValue<bool>("Notifications:EnablePush");
        Console.WriteLine($"Push Notifications: {enablePush}");

        // 5. Show that environment-specific files override base values
        Console.WriteLine("\n-- Environment overrides --");
        Console.WriteLine($"Version comes from appsettings.{environment}.json if it exists,");
        Console.WriteLine($"otherwise falls back to appsettings.json.");
        Console.WriteLine($"Current Version: {appSettings.Version}");
        Console.WriteLine($"Detailed Errors (typically true in Dev): {dbSettings.EnableDetailedErrors}");
    }
}
