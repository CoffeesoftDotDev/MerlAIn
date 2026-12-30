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
}

/// <summary>Result of processing one page; acts as the import checkpoint.</summary>
public sealed class BookPage
{
    public Guid BookId { get; set; }
    public int PageNumber { get; set; }
    public bool Failed { get; set; }
    public string Text { get; set; } = "";
    public string? Error { get; set; }
}

/// <summary>Which surface created a conversation.</summary>
public enum ThreadKind
{
    Chat,
    Agent,
}

/// <summary>A conversation; agent threads also keep the serialized agent session.</summary>
public sealed class ChatThread
{
    public Guid Id { get; set; }
    public ThreadKind Kind { get; set; }
    public required string Title { get; set; }
    public string? SessionState { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One message of a conversation.</summary>
public sealed class ChatMessageRecord
{
    public long Id { get; set; }
    public Guid ThreadId { get; set; }
    public required string Role { get; set; }
    public required string Text { get; set; }

    /// <summary>Structured answer (citations, quote, form) as JSON.</summary>
    public string? AnswerJson { get; set; }
    public DateTime CreatedAt { get; set; }
}
