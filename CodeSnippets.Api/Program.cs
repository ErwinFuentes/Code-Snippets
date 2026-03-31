using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// --- 1. Record Struct: value-type equality ---
app.MapGet("/persons/compare", () =>
{
    var person1 = new Person("Erwin", 31);
    var person2 = new Person("Erwin", 31);
    var person3 = new Person("John", 25);

    return Results.Ok(new
    {
        Person1 = person1,
        Person2 = person2,
        Person3 = person3,
        Person1EqualsPerson2 = person1 == person2,
        Person1EqualsPerson3 = person1 == person3
    });
})
.WithName("ComparePersons")
.WithTags("Record Struct");

app.MapPost("/persons", (Person person) =>
{
    return Results.Created($"/persons/{person.Name}", person);
})
.WithName("CreatePerson")
.WithTags("Record Struct");

// --- 2. CancellationToken: cooperative cancellation ---
app.MapGet("/tasks/long-running", async (CancellationToken cancellationToken) =>
{
    var steps = new List<string>();

    try
    {
        for (int i = 1; i <= 10; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            steps.Add($"Step {i}/10 completed");
            await Task.Delay(1000, cancellationToken);
        }

        return Results.Ok(new { Status = "Completed", Steps = steps });
    }
    catch (OperationCanceledException)
    {
        return Results.Ok(new { Status = "Cancelled", CompletedSteps = steps });
    }
})
.WithName("LongRunningTask")
.WithTags("CancellationToken");

app.MapGet("/tasks/with-timeout/{seconds:int}", async (int seconds) =>
{
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
    var steps = new List<string>();

    try
    {
        for (int i = 1; i <= 10; i++)
        {
            cts.Token.ThrowIfCancellationRequested();
            steps.Add($"Step {i}/10 completed");
            await Task.Delay(1000, cts.Token);
        }

        return Results.Ok(new { Status = "Completed", Steps = steps });
    }
    catch (OperationCanceledException)
    {
        return Results.Ok(new { Status = $"Cancelled after {seconds}s timeout", CompletedSteps = steps });
    }
})
.WithName("TaskWithTimeout")
.WithTags("CancellationToken");

// --- 3. Primary Constructors: dependency injection style ---
app.MapPost("/orders", (OrderRequest request) =>
{
    var order = new Order(request.Id, request.Product, request.Quantity);
    var discount = request.DiscountPercentage is > 0 and <= 100
        ? new Discount(request.DiscountPercentage.Value)
        : null;

    return Results.Created($"/orders/{order.Id}", new
    {
        Order = order,
        Discount = discount is not null
            ? new { discount.Percentage, discount.Multiplier }
            : null
    });
})
.WithName("CreateOrder")
.WithTags("Primary Constructors");

app.MapGet("/orders/discount/{percentage:decimal}", (decimal percentage) =>
{
    try
    {
        var discount = new Discount(percentage);
        return Results.Ok(new { discount.Percentage, discount.Multiplier });
    }
    catch (ArgumentOutOfRangeException ex)
    {
        return Results.BadRequest(new { Error = $"{ex.ParamName} must be between 0 and 100" });
    }
})
.WithName("CalculateDiscount")
.WithTags("Primary Constructors");

// --- 4. AppSettings: configuration reading ---
app.MapGet("/config/appsettings", (IConfiguration configuration) =>
{
    return Results.Ok(new
    {
        ApplicationName = configuration["AppSettings:ApplicationName"],
        Version = configuration["AppSettings:Version"],
        MaxRetries = configuration.GetValue<int>("AppSettings:MaxRetries"),
        Environment = app.Environment.EnvironmentName
    });
})
.WithName("GetAppSettings")
.WithTags("AppSettings");

app.MapGet("/config/database", (IConfiguration configuration) =>
{
    return Results.Ok(new
    {
        ConnectionString = configuration["Database:ConnectionString"],
        CommandTimeout = configuration.GetValue<int>("Database:CommandTimeout"),
        EnableDetailedErrors = configuration.GetValue<bool>("Database:EnableDetailedErrors")
    });
})
.WithName("GetDatabaseSettings")
.WithTags("AppSettings");

app.MapGet("/config/notifications", (IConfiguration configuration) =>
{
    return Results.Ok(new
    {
        Email = new
        {
            SmtpServer = configuration["Notifications:Email:SmtpServer"],
            Port = configuration.GetValue<int>("Notifications:Email:Port"),
            SenderAddress = configuration["Notifications:Email:SenderAddress"]
        },
        EnablePush = configuration.GetValue<bool>("Notifications:EnablePush")
    });
})
.WithName("GetNotificationSettings")
.WithTags("AppSettings");

// --- 5. Yield & Iterator Methods: lazy generation and async streaming ---
app.MapGet("/iterators/multiples/{count:int}", (int count) =>
{
    var results = new List<int>();

    foreach (var number in CreateMultiplesOfTen(count))
    {
        results.Add(number);
    }

    return Results.Ok(new { Count = count, Multiples = results });
})
.WithName("GetMultiplesOfTen")
.WithTags("Yield & Iterators");

app.MapGet("/iterators/logs/{count:int}", async (int count, CancellationToken cancellationToken) =>
{
    var entries = new List<string>();

    await foreach (var entry in GenerateLogEntriesAsync(count, cancellationToken))
    {
        entries.Add(entry);
    }

    return Results.Ok(new { Requested = count, Entries = entries });
})
.WithName("StreamLogEntries")
.WithTags("Yield & Iterators");

app.Run();

// --- Yield helper methods ---
static IEnumerable<int> CreateMultiplesOfTen(int count)
{
    for (int i = 1; i <= count; i++)
    {
        var tens = i * 10;

        if (tens > 100)
            yield break;

        yield return tens;
    }
}

static async IAsyncEnumerable<string> GenerateLogEntriesAsync(
    int count,
    [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    for (int i = 1; i <= count; i++)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Delay(200, cancellationToken);
        yield return $"[{DateTime.Now:HH:mm:ss.fff}] Log entry #{i}: Operation completed";
    }
}

// --- Types ---
public record struct Person(string Name, int Age);

public record Order(int Id, string Product, int Quantity);

public record OrderRequest(int Id, string Product, int Quantity, decimal? DiscountPercentage);

public class Discount(decimal percentage)
{
    public decimal Percentage { get; } = percentage is < 0 or > 100
        ? throw new ArgumentOutOfRangeException(nameof(percentage))
        : percentage;

    public decimal Multiplier { get; } = 1 - percentage / 100;
}
