using Microsoft.Extensions.DependencyInjection;

namespace CodeSnippets;

// --- Marker interfaces so the same class can be registered three different ways ---
// Each carries a unique Id created at construction time. By comparing Ids across
// resolutions and scopes we can SEE how each lifetime behaves.
public interface IOperation
{
    Guid Id { get; }
}

public interface ITransientOperation : IOperation;
public interface IScopedOperation : IOperation;
public interface ISingletonOperation : IOperation;

public class Operation : ITransientOperation, IScopedOperation, ISingletonOperation
{
    // A fresh Id every time the container constructs an instance.
    public Guid Id { get; } = Guid.NewGuid();
}

// A consumer that receives all three lifetimes via constructor injection.
public class OperationLogger(
    ITransientOperation transient,
    IScopedOperation scoped,
    ISingletonOperation singleton)
{
    public void LogIds(string label)
    {
        Console.WriteLine($"  {label}");
        Console.WriteLine($"    Transient: {Short(transient.Id)}");
        Console.WriteLine($"    Scoped:    {Short(scoped.Id)}");
        Console.WriteLine($"    Singleton: {Short(singleton.Id)}");
    }

    private static string Short(Guid id) => id.ToString()[..8];
}

public static class ServiceLifetimesExample
{
    public static void Run()
    {
        Console.WriteLine("\n=== DI Service Lifetimes in C# ===\n");

        // Register the SAME implementation under three different lifetimes.
        var services = new ServiceCollection();
        services.AddTransient<ITransientOperation, Operation>();
        services.AddScoped<IScopedOperation, Operation>();
        services.AddSingleton<ISingletonOperation, Operation>();
        services.AddTransient<OperationLogger>();

        // ValidateScopes:true makes the container throw if a Scoped service is
        // resolved from the root (the "captive dependency" bug) — see step 3.
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true });

        Console.WriteLine("Compare the first 8 chars of each Id across scopes:\n");

        // --- Scope #1 (think: web request #1) ---
        Console.WriteLine("-- Scope #1 --");
        using (var scope1 = provider.CreateScope())
        {
            // Resolve the logger twice within the SAME scope.
            scope1.ServiceProvider.GetRequiredService<OperationLogger>().LogIds("Resolution A");
            scope1.ServiceProvider.GetRequiredService<OperationLogger>().LogIds("Resolution B");
        }

        // --- Scope #2 (think: web request #2) ---
        Console.WriteLine("\n-- Scope #2 --");
        using (var scope2 = provider.CreateScope())
        {
            scope2.ServiceProvider.GetRequiredService<OperationLogger>().LogIds("Resolution C");
        }

        Console.WriteLine("""

            What to notice:
              Transient -> different on EVERY resolution (A, B and C all differ)
              Scoped    -> same within a scope (A == B), different across scopes (A != C)
              Singleton -> identical everywhere (A == B == C)
            """);

        // 3. The classic interview gotcha: the "captive dependency".
        Console.WriteLine("-- Captive dependency detection --");
        DemonstrateCaptiveDependency(provider);
    }

    private static void DemonstrateCaptiveDependency(ServiceProvider provider)
    {
        try
        {
            // Resolving a Scoped service straight from the ROOT provider (no scope)
            // would let a long-lived consumer "capture" it forever. ValidateScopes
            // catches this and throws instead of silently leaking state.
            _ = provider.GetRequiredService<IScopedOperation>();
            Console.WriteLine("  (no error — ValidateScopes was disabled)");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"  Caught captive-dependency error: {ex.Message}");
        }
    }
}
