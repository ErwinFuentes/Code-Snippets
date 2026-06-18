using System.Runtime.CompilerServices;

namespace CodeSnippets;

public static class YieldExample
{
    public static async Task RunAsync()
    {
        Console.WriteLine("=== Yield & Iterator Methods in C# ===\n");

        // 1. Basic yield return — lazy generation of multiples of 10
        Console.WriteLine("-- yield return: multiples of 10 (up to 100) --");
        var numbers = CreateSimpleIterator(15);

        foreach (var number in numbers)
        {
            Console.WriteLine($"  Received: {number}");
        }

        // 2. yield break — early termination
        Console.WriteLine("\n-- yield break: stops generation when value > 100 --");
        var capped = CreateSimpleIterator(5);

        foreach (var number in capped)
        {
            Console.WriteLine($"  Received: {number}");
        }

        // 3. Lazy evaluation — nothing runs until you iterate
        Console.WriteLine("\n-- Lazy evaluation demo --");
        var lazy = CreateSimpleIterator(3);
        Console.WriteLine("  Iterator created, but no output yet...");
        Console.WriteLine("  Now iterating:");

        foreach (var number in lazy)
        {
            Console.WriteLine($"  Received: {number}");
        }

        // 4. Async iterator — IAsyncEnumerable with simulated data source
        Console.WriteLine("\n-- async IAsyncEnumerable: streaming log entries --");

        await foreach (var entry in GenerateLogEntriesAsync(5))
        {
            Console.WriteLine($"  {entry}");
        }

        // 5. Async iterator with cancellation
        Console.WriteLine("\n-- async IAsyncEnumerable with cancellation (cancel after 3) --");
        using var cts = new CancellationTokenSource();
        var count = 0;

        try
        {
            await foreach (var entry in GenerateLogEntriesAsync(10, cts.Token))
            {
                Console.WriteLine($"  {entry}");
                count++;

                if (count >= 3)
                {
                    cts.Cancel();
                }
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("  Streaming cancelled after 3 entries.");
        }
    }

    // --- Synchronous iterator: yield return + yield break ---
    public static IEnumerable<int> CreateSimpleIterator(int count)
    {
        Console.WriteLine("  [Iterator] Starting the loop");

        for (int i = 1; i <= count; i++)
        {
            var tens = i * 10;

            if (tens > 100)
            {
                Console.WriteLine("  [Iterator] Value exceeded 100, yield break");
                yield break;
            }

            Console.WriteLine($"  [Iterator] Yielding {tens}");
            yield return tens;
        }

        Console.WriteLine("  [Iterator] Finished");
    }

    // --- Async iterator: IAsyncEnumerable with simulated async data source ---
    public static async IAsyncEnumerable<string> GenerateLogEntriesAsync(
        int count,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (int i = 1; i <= count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Simulate async I/O (e.g., reading from a file, API, or database)
            await Task.Delay(200, cancellationToken);

            yield return $"[{DateTime.Now:HH:mm:ss.fff}] Log entry #{i}: Operation completed";
        }
    }
}
