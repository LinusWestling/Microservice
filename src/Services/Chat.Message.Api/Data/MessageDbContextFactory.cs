using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chat.Message.Api.Data;

public sealed class MessageDbContextFactory : IDesignTimeDbContextFactory<MessageDbContext>
{
    public MessageDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("MESSAGE_DATABASE_URL") ??
            "Host=localhost;Port=5434;Database=messagedb;Username=chat;Password=chat";

        var optionsBuilder = new DbContextOptionsBuilder<MessageDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        return new MessageDbContext(optionsBuilder.Options);
    }
}
