using Microsoft.EntityFrameworkCore;

namespace Chat.User.Api.Data;

public sealed class UserDbContext(DbContextOptions<UserDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.Username).IsUnique();
            entity.Property(user => user.Id).HasColumnName("id");
            entity.Property(user => user.Username).HasColumnName("username").HasMaxLength(50);
            entity.Property(user => user.DisplayName).HasColumnName("display_name").HasMaxLength(100);
            entity.Property(user => user.PasswordHash).HasColumnName("password_hash").HasMaxLength(500);
            entity.Property(user => user.CreatedAtUtc).HasColumnName("created_at_utc");
            entity.Property(user => user.UpdatedAtUtc).HasColumnName("updated_at_utc");
        });
    }
}
