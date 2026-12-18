using ConsultHub.Ai.Data;
using ConsultHub.Ai.Domain;
using ConsultHub.Logic.Rag;
using ConsultHub.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Ai.Services;

public sealed record KnowledgeDocumentDto(Guid Id, string Title, string? ConsultantId, int ChunkCount, bool Embedded, DateTime CreatedAt);
public sealed record AddKnowledgeRequest(string? Title, string? ConsultantId, string? Text);

/// <summary>
/// Admin-managed knowledge base. Text is split into chunks and embedded (OpenAI or Voyage) so the most relevant passages
/// can be added to a consultant's prompt. Without an embedding provider it falls back to keyword matching.
/// </summary>
public sealed class KnowledgeService(AiDbContext db, EmbeddingService embeddings, TimeProvider clock, ILogger<KnowledgeService> logger)
{
    private const int MaxTextChars = 200_000;
    private const int MaxChunksScanned = 3000;
    private const double MinSemanticScore = 0.25;

    public async Task<IReadOnlyList<KnowledgeDocumentDto>> ListAsync(CancellationToken ct) =>
        await db.KnowledgeDocuments.AsNoTracking().OrderByDescending(d => d.CreatedAt)
            .Select(d => new KnowledgeDocumentDto(d.Id, d.Title, d.ConsultantId, d.ChunkCount, d.Embedded, d.CreatedAt)).ToListAsync(ct);

    public async Task<KnowledgeDocumentDto> AddAsync(AddKnowledgeRequest request, CancellationToken ct)
    {
        var title = request.Title?.Trim() ?? "";
        var text = request.Text?.Trim() ?? "";
        var consultant = string.IsNullOrWhiteSpace(request.ConsultantId) ? null : request.ConsultantId.Trim().ToLowerInvariant();
        if (title.Length is < 2 or > 160) throw AppException.BadRequest("validation_failed", "Enter a title (2-160 characters).");
        if (text.Length < 20 || text.Length > MaxTextChars) throw AppException.BadRequest("validation_failed", $"The text must be 20-{MaxTextChars} characters.");
        if (consultant is not null && ConsultHub.Logic.Ai.ConsultantCatalog.Find(consultant) is null)
            throw AppException.BadRequest("validation_failed", "Unknown consultant.");

        var pieces = Chunker.Split(text);
        IReadOnlyList<float[]>? vectors = null;
        if (embeddings.Available)
        {
            var all = new List<float[]>();
            foreach (var batch in pieces.Chunk(64)) all.AddRange(await embeddings.EmbedAsync(batch, isQuery: false, ct));
            vectors = all;
        }

        var doc = new KnowledgeDocument
        {
            Title = title, ConsultantId = consultant, ChunkCount = pieces.Count, Embedded = vectors is not null, CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.KnowledgeDocuments.Add(doc);
        for (var i = 0; i < pieces.Count; i++)
        {
            db.KnowledgeChunks.Add(new KnowledgeChunk
            {
                DocumentId = doc.Id, ConsultantId = consultant, Position = i, Text = pieces[i],
                Embedding = vectors is null ? null : VectorMath.Encode(vectors[i])
            });
        }
        await db.SaveChangesAsync(ct);
        return new KnowledgeDocumentDto(doc.Id, doc.Title, doc.ConsultantId, doc.ChunkCount, doc.Embedded, doc.CreatedAt);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var doc = await db.KnowledgeDocuments.SingleOrDefaultAsync(d => d.Id == id, ct) ?? throw AppException.NotFound("not_found", "Document not found.");
        db.KnowledgeDocuments.Remove(doc); // chunks are removed with it
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Most relevant passages for this consultant and question. Never throws: knowledge is a bonus, not a requirement.</summary>
    public async Task<IReadOnlyList<string>> SearchAsync(string consultantId, string query, CancellationToken ct, int k = 3)
    {
        try
        {
            var chunks = await db.KnowledgeChunks.AsNoTracking()
                .Where(c => c.ConsultantId == null || c.ConsultantId == consultantId)
                .Take(MaxChunksScanned).ToListAsync(ct);
            if (chunks.Count == 0) return [];

            var embedded = chunks.Where(c => c.Embedding != null).ToList();
            if (embeddings.Available && embedded.Count > 0)
            {
                var queryVector = (await embeddings.EmbedAsync([query], isQuery: true, ct))[0];
                return VectorMath.TopK(queryVector, embedded.Select(c => (c.Text, VectorMath.Decode(c.Embedding!))), k, MinSemanticScore)
                    .Select(s => s.Item).ToList();
            }

            return chunks.Select(c => (c.Text, Score: KeywordScorer.Score(query, c.Text)))
                .Where(x => x.Score >= 0.3).OrderByDescending(x => x.Score).Take(k).Select(x => x.Text).ToList();
        }
        catch (Exception ex) when (ex is AppException or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Knowledge search skipped.");
            return [];
        }
    }
}
