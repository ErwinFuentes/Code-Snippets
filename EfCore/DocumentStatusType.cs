namespace CodeSnippets.EfCore;

// Mirrors FahEvolution.Document.Api's DocumentStatusType so the examples use a
// realistic domain. The first six values are copied verbatim from that project;
// "Archived" is added purely to give the bulk-update / bulk-delete demos a target.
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
