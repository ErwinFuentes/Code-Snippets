namespace CodeSnippets;

public static class CancellationTokenExample
{
    public static async Task RunAsync()
    {
        using var cts = new CancellationTokenSource();

        cts.CancelAfter(TimeSpan.FromSeconds(3));

        try
        {
            await SimulateLongRunningTaskAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Task was cancelled!");
        }
    }

    private static async Task SimulateLongRunningTaskAsync(CancellationToken cancellationToken)
    {
        for (int i = 1; i <= 10; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Console.WriteLine($"Working... step {i}/10");
            await Task.Delay(1000, cancellationToken);
        }

        Console.WriteLine("Task completed successfully.");
    }
}
