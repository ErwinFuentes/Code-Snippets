using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Logging;

namespace CodeSnippets.EfCore;

// The DbContext for the EF Core feature demos.
//
// It has two constructors on purpose:
//   * parameterless  -> used by the console app; OnConfiguring wires up LocalDB itself
//   * DbContextOptions -> used by the API, which configures the provider through DI
public class SnippetsDbContext : DbContext
{
    // SQL Server LocalDB ships with Visual Studio — no install, no server to run.
    // A dedicated database keeps these demos isolated from any real data.
    public const string LocalDbConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=CodeSnippets_EfCore;Trusted_Connection=True;TrustServerCertificate=True;";

    public SnippetsDbContext()
    {
    }

    public SnippetsDbContext(DbContextOptions<SnippetsDbContext> options) : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentTag> DocumentTags => Set<DocumentTag>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Only self-configure when the API's DI container hasn't already done it.
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder
                .UseSqlServer(LocalDbConnectionString)
                // Echo the generated SQL to the console so each feature's effect is visible.
                .LogTo(Console.WriteLine, [DbLoggerCategory.Database.Command.Name], LogLevel.Information)
                .EnableSensitiveDataLogging();
        }
    }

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

            // Store the enum as its name ("IndexingCompleted") instead of an int —
            // exactly how FahEvolution.Document.Api persists Status.
            entity.Property(p => p.Status)
                .HasMaxLength(100)
                .IsRequired()
                .HasConversion(new EnumToStringConverter<DocumentStatusType>());

            // FEATURE 5: a GLOBAL QUERY FILTER. EF appends "WHERE IsDeleted = 0" to
            // every query for Document automatically, so soft-deleted rows disappear
            // from normal reads. IgnoreQueryFilters() is how you opt back out.
            entity.HasQueryFilter(d => !d.IsDeleted);

            // One-to-many: a document has many tags (cascade delete the tags with it).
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

    // Drops and recreates the database, then inserts a known set of rows so every
    // run of the demos starts from the same predictable state.
    public void ResetAndSeed()
    {
        Database.EnsureDeleted();
        Database.EnsureCreated();

        var now = DateTimeOffset.UtcNow;

        var documents = new List<Document>
        {
            new()
            {
                Filename = "annual-report", Extension = "pdf",
                UriLocation = "https://blob.example/annual-report.pdf",
                Status = DocumentStatusType.IndexingCompleted,
                CreatedAt = now.AddDays(-120),
                Tags = [new() { Label = "finance" }, new() { Label = "2024" }, new() { Label = "public" }]
            },
            new()
            {
                Filename = "invoice-8841", Extension = "pdf",
                UriLocation = "https://blob.example/invoice-8841.pdf",
                Status = DocumentStatusType.IndexingCompleted,
                CreatedAt = now.AddDays(-90),
                Tags = [new() { Label = "invoice" }, new() { Label = "billing" }]
            },
            new()
            {
                Filename = "handbook", Extension = "docx",
                UriLocation = "https://blob.example/handbook.docx",
                Status = DocumentStatusType.ContentUploaded,
                CreatedAt = now.AddDays(-15),
                Tags = [new() { Label = "hr" }]
            },
            new()
            {
                Filename = "scan-corrupt", Extension = "tiff",
                UriLocation = null,
                Status = DocumentStatusType.IndexingFailed,
                CreatedAt = now.AddDays(-200),
                Tags = [new() { Label = "scan" }]
            },
            new()
            {
                Filename = "old-memo", Extension = "txt",
                UriLocation = "https://blob.example/old-memo.txt",
                Status = DocumentStatusType.IndexingFailed,
                CreatedAt = now.AddDays(-300),
                Tags = []
            },
            new()
            {
                // Soft-deleted: hidden by the global query filter unless we ignore it.
                Filename = "removed-draft", Extension = "docx",
                UriLocation = "https://blob.example/removed-draft.docx",
                Status = DocumentStatusType.Created,
                CreatedAt = now.AddDays(-10),
                IsDeleted = true,
                Tags = [new() { Label = "draft" }]
            }
        };

        Documents.AddRange(documents);
        SaveChanges();
    }
}
