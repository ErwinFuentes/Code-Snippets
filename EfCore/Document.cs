namespace CodeSnippets.EfCore;

// The Document entity mirrors the real FahEvolution.Document.Api schema
// (Id / Filename / Extension / UriLocation / Status / CreatedAt / UpdatedAt),
// with two additions that let us demo two more EF Core features:
//
//   * Tags       -> a child collection, so Include(...).AsSplitQuery() is meaningful (feature 1)
//   * IsDeleted  -> a soft-delete flag driving a global query filter          (feature 5)
public class Document
{
    public long Id { get; set; }
    public string Filename { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string? UriLocation { get; set; }
    public DocumentStatusType Status { get; set; } = DocumentStatusType.Unknown;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }

    // Soft-delete flag. A global query filter hides rows where this is true,
    // so every normal query silently ignores "deleted" documents (feature 5).
    public bool IsDeleted { get; set; }

    // One-to-many navigation. Loading these alongside the document is what makes
    // query splitting (AsSplitQuery) a useful optimization (feature 1).
    public List<DocumentTag> Tags { get; set; } = [];
}

// A simple child row belonging to a Document (e.g. a label like "invoice" or "2024").
public class DocumentTag
{
    public long Id { get; set; }
    public long DocumentId { get; set; }
    public string Label { get; set; } = string.Empty;

    public Document Document { get; set; } = null!;
}
