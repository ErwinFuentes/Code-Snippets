using Microsoft.EntityFrameworkCore;

namespace CodeSnippets.EfCore;

// Demonstrates the "5 EF Core features you need to know" against a realistic
// Document domain, backed by SQL Server LocalDB. Each feature runs real SQL —
// watch the console for the generated statements EF emits (LogTo is enabled in
// SnippetsDbContext).
public static class EfCoreFeaturesExample
{
    public static async Task RunAsync()
    {
        Console.WriteLine("\n=== 5 EF Core Features (SQL Server LocalDB) ===\n");

        await using var context = new SnippetsDbContext();

        Console.WriteLine("Seeding a fresh CodeSnippets_EfCore database...");
        context.ResetAndSeed();
        Console.WriteLine("Seeded 6 documents (one soft-deleted) with tags.\n");

        await SplitQueryDemo(context);
        await BulkUpdateDemo(context);
        await RawSqlDemo(context);
        await BulkDeleteDemo(context);
        await IgnoreQueryFiltersDemo(context);

        Console.WriteLine("\n=== EF Core demos complete ===");
    }

    // FEATURE 1: Query splitting.
    // Include(...) with a collection normally emits ONE query with a JOIN, which
    // duplicates the parent's columns on every child row (cartesian explosion).
    // AsSplitQuery() instead runs one query per collection and stitches them in
    // memory — no duplicated parent data. Watch the log: you'll see TWO SELECTs.
    private static async Task SplitQueryDemo(SnippetsDbContext context)
    {
        Console.WriteLine("--- 1. Query splitting: AsSplitQuery() ---");

        var document = await context.Documents
            .Include(d => d.Tags)
            .AsSplitQuery()
            .FirstAsync(d => d.Filename == "annual-report");

        Console.WriteLine(
            $"Loaded '{document.Filename}.{document.Extension}' with {document.Tags.Count} tags " +
            $"({string.Join(", ", document.Tags.Select(t => t.Label))}) using two separate queries.\n");
    }

    // FEATURE 2: Bulk update.
    // ExecuteUpdate issues a single SQL UPDATE straight to the database. No entities
    // are loaded, and it BYPASSES the change tracker / SaveChanges. Because it runs
    // immediately and outside the unit of work, wrap it in a transaction when it must
    // stay consistent with other tracked changes.
    private static async Task BulkUpdateDemo(SnippetsDbContext context)
    {
        Console.WriteLine("--- 2. Bulk update: ExecuteUpdate() ---");

        var cutoff = DateTimeOffset.UtcNow.AddDays(-100);

        await using var transaction = await context.Database.BeginTransactionAsync();

        var updated = await context.Documents
            .Where(d => d.CreatedAt < cutoff && d.Status == DocumentStatusType.IndexingCompleted)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(d => d.Status, DocumentStatusType.Archived)
                .SetProperty(d => d.UpdatedAt, DateTimeOffset.UtcNow));

        await transaction.CommitAsync();

        Console.WriteLine($"Archived {updated} completed document(s) older than 100 days — one UPDATE, zero entities loaded.\n");
    }

    // FEATURE 3: Raw SQL.
    // FromSql runs hand-written SQL but still returns fully-mapped, tracked entities.
    // The interpolated {id} is turned into a SAFE parameter (not string concatenation).
    // Here we use a SQL Server-only feature — the WITH (UPDLOCK, ROWLOCK) hint — which
    // is the equivalent of the post's "SELECT ... FOR UPDATE": it locks the row for the
    // life of the transaction so no one else can grab it (a "claim this row" pattern).
    private static async Task RawSqlDemo(SnippetsDbContext context)
    {
        Console.WriteLine("--- 3. Raw SQL: FromSql() with a row lock ---");

        var id = await context.Documents
            .Where(d => d.Filename == "invoice-8841")
            .Select(d => d.Id)
            .FirstAsync();

        await using var transaction = await context.Database.BeginTransactionAsync();

        var document = await context.Documents
            .FromSql($"SELECT * FROM Documents WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
            .SingleAsync();

        Console.WriteLine($"Row-locked '{document.Filename}' (Id {document.Id}) via raw SQL; releasing the lock on commit.");

        await transaction.CommitAsync();
        Console.WriteLine();
    }

    // FEATURE 4: Bulk delete.
    // ExecuteDelete is the delete twin of ExecuteUpdate: a single DELETE, no entities
    // loaded, and it also bypasses the change tracker. Same rule — wrap in a transaction
    // when it must be consistent with other work.
    private static async Task BulkDeleteDemo(SnippetsDbContext context)
    {
        Console.WriteLine("--- 4. Bulk delete: ExecuteDelete() ---");

        var deleted = await context.Documents
            .Where(d => d.Status == DocumentStatusType.IndexingFailed)
            .ExecuteDeleteAsync();

        Console.WriteLine($"Purged {deleted} failed-indexing document(s) — one DELETE, zero entities loaded.\n");
    }

    // FEATURE 5: Ignoring query filters.
    // The context defines a GLOBAL query filter (WHERE IsDeleted = 0), so soft-deleted
    // rows are invisible to every normal query. IgnoreQueryFilters() bypasses that —
    // useful for admin/cleanup views, but "use with caution": you're stepping outside
    // a safety net that normally hides data.
    private static async Task IgnoreQueryFiltersDemo(SnippetsDbContext context)
    {
        Console.WriteLine("--- 5. Ignoring query filters: IgnoreQueryFilters() ---");

        var visible = await context.Documents.CountAsync();
        var all = await context.Documents.IgnoreQueryFilters().CountAsync();

        var hidden = await context.Documents
            .IgnoreQueryFilters()
            .Where(d => d.IsDeleted)
            .Select(d => d.Filename)
            .ToListAsync();

        Console.WriteLine($"Normal query sees {visible} document(s); IgnoreQueryFilters() sees {all}.");
        Console.WriteLine($"Hidden by the soft-delete filter: {string.Join(", ", hidden)}\n");
    }
}
