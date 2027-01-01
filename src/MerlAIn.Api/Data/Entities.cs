namespace MerlAIn.Api.Data;

/// <summary>Local account. (Provider, Subject) leaves room for OIDC without a destructive migration.</summary>
public sealed class Account
{
    public Guid Id { get; set; }
    public required string Provider { get; set; }
    public required string Subject { get; set; }
    public required string Username { get; set; }
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

/// <summary>Server-side session; only the token hash is stored.</summary>
public sealed class LoginSession
{
    public required string TokenHash { get; set; }
    public Guid AccountId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}

/// <summary>A conversation of an account; the title is stored protected (ADR 0012).</summary>
public sealed class StoredConversation
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public required string Title { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>The last exchange, or the creation when there is none: the 30 days count from here.</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One message; its text and its answer are stored protected.</summary>
public sealed class StoredMessage
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public required string Role { get; set; }
    public required string Text { get; set; }
    public string? Answer { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Import state of a book.</summary>
public enum BookStatus
{
    Queued,
    Processing,
    Ready,
    Partial,
    Failed,
}

/// <summary>An imported PDF rulebook.</summary>
public sealed class Book
{
    public Guid Id { get; set; }
    public required string Sha256 { get; set; }
    public required string FileName { get; set; }
    public required string Title { get; set; }
    public string Game { get; set; } = "";
    public string Edition { get; set; } = "";
    public string Language { get; set; } = "";
    public long SizeBytes { get; set; }
    public int PageCount { get; set; }
    public int ProcessedPages { get; set; }
    public BookStatus Status { get; set; }
    public bool ForceOcr { get; set; }
    public bool MetadataConfirmed { get; set; }
    public string? Error { get; set; }

    /// <summary>Set when search indexing failed; the user restarts it manually.</summary>
    public string? IndexError { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>The importer that holds the book; null while nobody does (waiting, or released at a stop).</summary>
    public string? LeaseOwner { get; set; }

    /// <summary>
    /// Until when the holder keeps the book. While nobody holds it, the time before which the sweeper leaves it alone.
    /// </summary>
    public DateTime? LeaseExpiresAt { get; set; }
}

/// <summary>Severity of an import log entry.</summary>
public enum ImportLogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>One event of a book import, kept for the user to read.</summary>
public sealed class ImportLog
{
    public long Id { get; set; }
    public Guid BookId { get; set; }
    public DateTime At { get; set; }
    public ImportLogLevel Level { get; set; }
    public int? PageNumber { get; set; }
    public required string Message { get; set; }
}

/// <summary>Result of processing one page; acts as the import checkpoint.</summary>
public sealed class BookPage
{
    public Guid BookId { get; set; }
    public int PageNumber { get; set; }
    public bool Failed { get; set; }
    public string Text { get; set; } = "";
    public string? Error { get; set; }

    /// <summary>A forced retry must read this page again; its text stays until that succeeds.</summary>
    public bool Outdated { get; set; }
}
