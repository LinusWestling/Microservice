using Microsoft.EntityFrameworkCore;

namespace Chat.Message.Api.Data;

public sealed class MessageDbContext(DbContextOptions<MessageDbContext> options) : DbContext(options)
{
    public DbSet<MessageEntity> Messages => Set<MessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MessageEntity>(entity =>
        {
            entity.ToTable("messages");
            entity.HasKey(message => message.Id);
            entity.HasIndex(message => message.Room);
            entity.HasIndex(message => message.SenderId);
            entity.HasIndex(message => message.CreatedAtUtc);
            entity.Property(message => message.Id).HasColumnName("id");
            entity.Property(message => message.SenderId).HasColumnName("sender_id");
            entity.Property(message => message.SenderNameSnapshot).HasColumnName("sender_name_snapshot").HasMaxLength(100);
            entity.Property(message => message.Room).HasColumnName("room").HasMaxLength(50);
            entity.Property(message => message.Content).HasColumnName("content");
            entity.Property(message => message.CreatedAtUtc).HasColumnName("created_at_utc");
        });
    }
}
