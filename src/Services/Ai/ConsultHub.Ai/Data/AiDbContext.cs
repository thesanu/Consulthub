using ConsultHub.Ai.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Ai.Data;

public class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ChatMessage> Messages => Set<ChatMessage>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();
    public DbSet<KnowledgeChunk> KnowledgeChunks => Set<KnowledgeChunk>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("ai");
        b.Entity<Conversation>(e =>
        {
            e.ToTable("conversations");
            e.HasKey(x => x.Id);
            e.Property(x => x.ConsultantId).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(120).IsRequired();
            e.HasIndex(x => new { x.UserId, x.UpdatedAt });
        });

        b.Entity<ChatMessage>(e =>
        {
            e.ToTable("messages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Role).HasMaxLength(16).IsRequired();
            e.Property(x => x.Model).HasMaxLength(64);
            e.HasIndex(x => new { x.ConversationId, x.CreatedAt });
            e.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Report>(e =>
        {
            e.ToTable("reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.ConsultantId).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Model).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
            e.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<KnowledgeDocument>(e =>
        {
            e.ToTable("knowledge_documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.ConsultantId).HasMaxLength(32);
        });

        b.Entity<KnowledgeChunk>(e =>
        {
            e.ToTable("knowledge_chunks");
            e.HasKey(x => x.Id);
            e.Property(x => x.ConsultantId).HasMaxLength(32);
            e.HasIndex(x => x.DocumentId);
            e.HasOne<KnowledgeDocument>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
