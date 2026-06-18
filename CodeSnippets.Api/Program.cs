using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// --- Options Pattern: bind + validate config, fail fast at startup ---
builder.Services.AddOptions<WeatherApiOptions>()
    .Bind(builder.Configuration.GetSection(WeatherApiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// --- DI Service Lifetimes: same implementation, three lifetimes ---
builder.Services.AddTransient<ITransientOperation, Operation>();
builder.Services.AddScoped<IScopedOperation, Operation>();
builder.Services.AddSingleton<ISingletonOperation, Operation>();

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

// --- 6. Result Pattern: success or failure as data, not exceptions ---
app.MapPost("/customers/register", (CustomerRegistration request) =>
{
    Result<Customer> result = CustomerService.Register(request.Email, request.Age);

    // Translate the Result into the right HTTP response at the edge.
    return result.Match(
        onSuccess: customer => Results.Created($"/customers/{customer.Email}", customer),
        onFailure: error => Results.BadRequest(new { error.Code, error.Message }));
})
.WithName("RegisterCustomer")
.WithTags("Result Pattern");

app.MapGet("/customers/loyalty-tier/{age:int}", (int age) =>
{
    var tier = CustomerService.Register("demo@example.com", age)
        .Bind(CustomerService.AssignLoyaltyTier);

    return tier.Match(
        onSuccess: t => Results.Ok(new { Age = age, Tier = t }),
        onFailure: error => Results.BadRequest(new { error.Code, error.Message }));
})
.WithName("GetLoyaltyTier")
.WithTags("Result Pattern");

// --- 7. Options Pattern: typed, validated config injected via IOptions<T> ---
app.MapGet("/config/weather-api", (IOptions<WeatherApiOptions> options) =>
{
    var value = options.Value;
    return Results.Ok(new
    {
        value.BaseUrl,
        ApiKey = value.ApiKey.Length <= 4 ? "****" : $"{value.ApiKey[..2]}****{value.ApiKey[^2..]}",
        value.TimeoutSeconds
    });
})
.WithName("GetWeatherApiOptions")
.WithTags("Options Pattern");

// --- 8. DI Service Lifetimes: compare Ids within and across requests ---
app.MapGet("/di/lifetimes", (
    ITransientOperation transient1,
    IScopedOperation scoped1,
    ISingletonOperation singleton1,
    IServiceProvider requestServices) =>
{
    // Resolve a second time from the SAME request scope to expose the difference.
    var transient2 = requestServices.GetRequiredService<ITransientOperation>();
    var scoped2 = requestServices.GetRequiredService<IScopedOperation>();

    return Results.Ok(new
    {
        Transient = new
        {
            First = transient1.Id,
            Second = transient2.Id,
            Note = "New instance on every resolution — even within one request."
        },
        Scoped = new
        {
            First = scoped1.Id,
            Second = scoped2.Id,
            Note = "Same within a request; call again to see a new Id next request."
        },
        Singleton = new
        {
            singleton1.Id,
            Note = "Identical across every request until the app restarts."
        }
    });
})
.WithName("CompareServiceLifetimes")
.WithTags("DI Lifetimes");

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

// --- 6. Result Pattern types ---
public readonly record struct Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);
}

public class Result<T>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public Error Error { get; }

    private Result(T value)
    {
        IsSuccess = true;
        Value = value;
        Error = Error.None;
    }

    private Result(Error error)
    {
        IsSuccess = false;
        Value = default;
        Error = error;
    }

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);

    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(Value!) : onFailure(Error);

    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> next) =>
        IsSuccess ? next(Value!) : Result<TOut>.Failure(Error);
}

public record Customer(string Email, int Age);

public record CustomerRegistration(string Email, int Age);

public static class CustomerService
{
    public static Result<Customer> Register(string email, int age)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return new Error("Customer.InvalidEmail", $"'{email}' is not a valid email address.");

        if (age < 18)
            return new Error("Customer.Underage", "Customer must be at least 18 years old.");

        return new Customer(email, age);
    }

    public static Result<string> AssignLoyaltyTier(Customer customer)
    {
        if (customer.Age >= 65)
            return "Senior";
        if (customer.Age >= 18)
            return "Standard";

        return new Error("Customer.NoTier", "No loyalty tier available.");
    }
}

// --- 7. Options Pattern type ---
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

// --- 8. DI Service Lifetimes types ---
public interface IOperation
{
    Guid Id { get; }
}

public interface ITransientOperation : IOperation;
public interface IScopedOperation : IOperation;
public interface ISingletonOperation : IOperation;

public class Operation : ITransientOperation, IScopedOperation, ISingletonOperation
{
    public Guid Id { get; } = Guid.NewGuid();
}
