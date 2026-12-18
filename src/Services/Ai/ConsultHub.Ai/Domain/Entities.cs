namespace ConsultHub.Ai.Domain;

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string ConsultantId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string IntakeJson { get; set; } = "{}";
    public bool IsBookmarked { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = "user"; // user | assistant
    public string Content { get; set; } = string.Empty;
    public string? Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int Feedback { get; set; } // -1, 0, 1
    /// <summary>JSON list of web sources used for this answer (research mode), or null.</summary>
    public string? SourcesJson { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Report
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Guid UserId { get; set; }
    public string ConsultantId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Markdown { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>Reference text added by admins (career guides, exam calendars, college info) that consultants can draw on.</summary>
public class KnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    /// <summary>Null = used by every consultant.</summary>
    public string? ConsultantId { get; set; }
    public int ChunkCount { get; set; }
    public bool Embedded { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class KnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public string? ConsultantId { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = string.Empty;
    /// <summary>Base64 of the embedding vector; null when no embedding provider was configured when it was added.</summary>
    public string? Embedding { get; set; }
}
