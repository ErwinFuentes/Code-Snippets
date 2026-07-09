using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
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

// --- EF Core Features: register the DbContext against SQL Server LocalDB ---
builder.Services.AddDbContext<SnippetsDbContext>(options =>
    options.UseSqlServer(SnippetsDbContext.LocalDbConnectionString));

var app = builder.Build();

// Seed a fresh demo database on startup so the EF Core endpoints have data to work with.
// (Destructive endpoints below mutate it; POST /documents/reseed restores this state.)
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<SnippetsDbContext>().ResetAndSeed();
}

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

// --- 9. EF Core Features: five features demonstrated over HTTP (SQL Server LocalDB) ---

// FEATURE 1: Query splitting. Include(...) with AsSplitQuery() loads the document and
// its tags as TWO separate queries instead of one JOIN (avoids the cartesian explosion).
app.MapGet("/documents/{id:long}/split", async (long id, SnippetsDbContext db) =>
{
    var document = await db.Documents
        .Include(d => d.Tags)
        .AsSplitQuery()
        .FirstOrDefaultAsync(d => d.Id == id);

    return document is null
        ? Results.NotFound()
        : Results.Ok(new
        {
            document.Id,
            document.Filename,
            document.Extension,
            Status = document.Status.ToString(),
            Tags = document.Tags.Select(t => t.Label),
            Note = "Loaded via AsSplitQuery — one query for the document, one for its tags."
        });
})
.WithName("GetDocumentSplitQuery")
.WithTags("EF Core Features");

// FEATURE 2: Bulk update. ExecuteUpdate issues a single UPDATE straight to the DB,
// bypassing the change tracker — wrapped in a transaction for consistency.
app.MapPost("/documents/archive-older-than/{days:int}", async (int days, SnippetsDbContext db) =>
{
    var cutoff = DateTimeOffset.UtcNow.AddDays(-days);

    await using var transaction = await db.Database.BeginTransactionAsync();

    var updated = await db.Documents
        .Where(d => d.CreatedAt < cutoff && d.Status == DocumentStatusType.IndexingCompleted)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(d => d.Status, DocumentStatusType.Archived)
            .SetProperty(d => d.UpdatedAt, DateTimeOffset.UtcNow));

    await transaction.CommitAsync();

    return Results.Ok(new
    {
        Archived = updated,
        Note = $"One UPDATE set Status=Archived on completed documents older than {days} days. No entities loaded."
    });
})
.WithName("BulkArchiveDocuments")
.WithTags("EF Core Features");

// FEATURE 3: Raw SQL. FromSql runs hand-written SQL (with the SQL Server WITH (UPDLOCK,
// ROWLOCK) row-lock hint — the "SELECT ... FOR UPDATE" equivalent) and returns a mapped,
// tracked entity. The {id} is parameterized automatically — safe from SQL injection.
app.MapGet("/documents/{id:long}/raw", async (long id, SnippetsDbContext db) =>
{
    await using var transaction = await db.Database.BeginTransactionAsync();

    var document = await db.Documents
        .FromSql($"SELECT * FROM Documents WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
        .SingleOrDefaultAsync();

    await transaction.CommitAsync();

    return document is null
        ? Results.NotFound()
        : Results.Ok(new
        {
            document.Id,
            document.Filename,
            Status = document.Status.ToString(),
            Note = "Fetched with raw SQL + a row lock held until the transaction committed."
        });
})
.WithName("GetDocumentRawSql")
.WithTags("EF Core Features");

// FEATURE 4: Bulk delete. ExecuteDelete issues a single DELETE straight to the DB,
// bypassing the change tracker. Here it purges documents whose indexing failed.
app.MapDelete("/documents/purge-failed", async (SnippetsDbContext db) =>
{
    var deleted = await db.Documents
        .Where(d => d.Status == DocumentStatusType.IndexingFailed)
        .ExecuteDeleteAsync();

    return Results.Ok(new
    {
        Deleted = deleted,
        Note = "One DELETE removed all failed-indexing documents. No entities loaded."
    });
})
.WithName("BulkDeleteFailedDocuments")
.WithTags("EF Core Features");

// FEATURE 5: Ignoring query filters. A global filter (WHERE IsDeleted = 0) normally hides
// soft-deleted rows. Pass ?includeDeleted=true to call IgnoreQueryFilters() and see them.
app.MapGet("/documents", async (bool? includeDeleted, SnippetsDbContext db) =>
{
    var query = includeDeleted == true
        ? db.Documents.IgnoreQueryFilters()
        : db.Documents;

    var documents = await query
        .OrderBy(d => d.Id)
        .Select(d => new
        {
            d.Id,
            d.Filename,
            Status = d.Status.ToString(),
            d.IsDeleted
        })
        .ToListAsync();

    return Results.Ok(new
    {
        IncludeDeleted = includeDeleted == true,
        Count = documents.Count,
        Documents = documents,
        Note = includeDeleted == true
            ? "IgnoreQueryFilters() — soft-deleted rows are included."
            : "Global query filter active — soft-deleted rows are hidden."
    });
})
.WithName("ListDocuments")
.WithTags("EF Core Features");

// Convenience: restore the seeded demo data after the destructive endpoints above.
app.MapPost("/documents/reseed", (SnippetsDbContext db) =>
{
    db.ResetAndSeed();
    return Results.Ok(new { Note = "Demo database reset to its seeded state." });
})
.WithName("ReseedDocuments")
.WithTags("EF Core Features");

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

// --- 9. EF Core Features types ---
// Duplicated from the console project (the two projects don't share source). Mirrors the
// real FahEvolution.Document.Api Document schema, plus a Tags collection (for query
// splitting) and an IsDeleted flag (for the global query filter).
public enum DocumentStatusType
{
    Unknown = 0,
    Created = 1,
    ContentUploaded = 2,
    IndexingStarted = 3,
    IndexingCompleted = 4,
    IndexingFailed = 5,
    Archived = 6
}

public class Document
{
    public long Id { get; set; }
    public string Filename { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string? UriLocation { get; set; }
    public DocumentStatusType Status { get; set; } = DocumentStatusType.Unknown;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public List<DocumentTag> Tags { get; set; } = [];
}

public class DocumentTag
{
    public long Id { get; set; }
    public long DocumentId { get; set; }
    public string Label { get; set; } = string.Empty;
    public Document Document { get; set; } = null!;
}

public class SnippetsDbContext : DbContext
{
    // A dedicated database keeps the API's demo data isolated from the console project's.
    public const string LocalDbConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=CodeSnippets_EfCore_Api;Trusted_Connection=True;TrustServerCertificate=True;";

    public SnippetsDbContext(DbContextOptions<SnippetsDbContext> options) : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentTag> DocumentTags => Set<DocumentTag>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Document>(entity =>
        {
            entity.ToTable("Documents");
            entity.HasKey(d => d.Id);

            entity.Property(p => p.Filename).HasMaxLength(255).IsRequired();
            entity.Property(p => p.Extension).HasMaxLength(100).IsRequired();
            entity.Property(p => p.UriLocation).HasMaxLength(2083);
            entity.Property(p => p.CreatedAt).IsRequired();

            // Store the enum as its name — like FahEvolution.Document.Api does.
            entity.Property(p => p.Status)
                .HasMaxLength(100)
                .IsRequired()
                .HasConversion(new EnumToStringConverter<DocumentStatusType>());

            // Global query filter: soft-deleted rows disappear from normal queries (feature 5).
            entity.HasQueryFilter(d => !d.IsDeleted);

            entity.HasMany(d => d.Tags)
                .WithOne(t => t.Document)
                .HasForeignKey(t => t.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentTag>(entity =>
        {
            entity.ToTable("DocumentTags");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Label).HasMaxLength(100).IsRequired();

            // Mirror the parent's soft-delete filter so a deleted document's tags are
            // hidden too (keeps the required relationship consistent under the filter).
            entity.HasQueryFilter(t => !t.Document.IsDeleted);
        });
    }

    // Drops and recreates the database, then inserts a known set of rows.
    public void ResetAndSeed()
    {
        Database.EnsureDeleted();
        Database.EnsureCreated();

        var now = DateTimeOffset.UtcNow;

        Documents.AddRange(
            new Document
            {
                Filename = "annual-report", Extension = "pdf",
                UriLocation = "https://blob.example/annual-report.pdf",
                Status = DocumentStatusType.IndexingCompleted,
                CreatedAt = now.AddDays(-120),
                Tags = [new() { Label = "finance" }, new() { Label = "2024" }, new() { Label = "public" }]
            },
            new Document
            {
                Filename = "invoice-8841", Extension = "pdf",
                UriLocation = "https://blob.example/invoice-8841.pdf",
                Status = DocumentStatusType.IndexingCompleted,
                CreatedAt = now.AddDays(-90),
                Tags = [new() { Label = "invoice" }, new() { Label = "billing" }]
            },
            new Document
            {
                Filename = "handbook", Extension = "docx",
                UriLocation = "https://blob.example/handbook.docx",
                Status = DocumentStatusType.ContentUploaded,
                CreatedAt = now.AddDays(-15),
                Tags = [new() { Label = "hr" }]
            },
            new Document
            {
                Filename = "scan-corrupt", Extension = "tiff",
                UriLocation = null,
                Status = DocumentStatusType.IndexingFailed,
                CreatedAt = now.AddDays(-200),
                Tags = [new() { Label = "scan" }]
            },
            new Document
            {
                Filename = "old-memo", Extension = "txt",
                UriLocation = "https://blob.example/old-memo.txt",
                Status = DocumentStatusType.IndexingFailed,
                CreatedAt = now.AddDays(-300),
                Tags = []
            },
            new Document
            {
                // Soft-deleted: hidden by the global query filter unless ignored.
                Filename = "removed-draft", Extension = "docx",
                UriLocation = "https://blob.example/removed-draft.docx",
                Status = DocumentStatusType.Created,
                CreatedAt = now.AddDays(-10),
                IsDeleted = true,
                Tags = [new() { Label = "draft" }]
            });

        SaveChanges();
    }
}
