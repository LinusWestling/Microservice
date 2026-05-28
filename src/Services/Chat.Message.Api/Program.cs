using Microsoft.EntityFrameworkCore;
using Chat.Contracts;
using Chat.Message.Api.Data;
using Chat.Message.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var httpPort = builder.Configuration.GetValue("MESSAGE_SERVICE_HTTP_PORT", 8003);
builder.WebHost.UseUrls($"http://0.0.0.0:{httpPort}");

var connectionString =
    builder.Configuration["MESSAGE_DATABASE_URL"] ??
    builder.Configuration.GetConnectionString("MessageDb") ??
    "Host=localhost;Port=5434;Database=messagedb;Username=chat;Password=chat";

builder.Services.AddDbContext<MessageDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<UserProfileLookupClient>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddScoped<MessageWriteService>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<MessageDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/messages", async (
    CreateMessageRequest request,
    HttpContext httpContext,
    MessageWriteService messageWriteService,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(httpContext.Request.Headers["X-User-Id"], out var senderId))
    {
        return Results.BadRequest(new { detail = "Missing or invalid X-User-Id header." });
    }

    var senderName = httpContext.Request.Headers["X-Display-Name"].FirstOrDefault()
                     ?? httpContext.Request.Headers["X-Username"].FirstOrDefault()
                     ?? "Unknown User";

    try
    {
        var entity = await messageWriteService.CreateAndPublishAsync(
            senderId,
            senderName,
            request.Room,
            request.Content,
            resolveDisplayNameFromGrpc: true,
            cancellationToken);

        return Results.Created($"/messages/{entity.Id}", ToResponse(entity));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { detail = ex.Message });
    }
});

app.MapPost("/internal/bot-messages", async (
    CreateMessageRequest request,
    HttpContext httpContext,
    MessageWriteService messageWriteService,
    CancellationToken cancellationToken) =>
{
    if (!string.Equals(httpContext.Request.Headers["X-Internal-Caller"], "bot-service", StringComparison.Ordinal))
    {
        return Results.Unauthorized();
    }

    if (!Guid.TryParse(httpContext.Request.Headers["X-User-Id"], out var senderId))
    {
        return Results.BadRequest(new { detail = "Missing or invalid X-User-Id header." });
    }

    var senderName = httpContext.Request.Headers["X-Display-Name"].FirstOrDefault() ?? "Chat Bot";

    try
    {
        var entity = await messageWriteService.CreateAndPublishAsync(
            senderId,
            senderName,
            request.Room,
            request.Content,
            resolveDisplayNameFromGrpc: false,
            cancellationToken);

        return Results.Created($"/messages/{entity.Id}", ToResponse(entity));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { detail = ex.Message });
    }
});

app.MapGet("/messages", async (
    string? room,
    int? limit,
    int? offset,
    MessageDbContext dbContext,
    CancellationToken cancellationToken) =>
{
    var normalizedRoom = string.IsNullOrWhiteSpace(room) ? "general" : room.Trim();
    var normalizedLimit = limit.GetValueOrDefault(50);
    var normalizedOffset = offset.GetValueOrDefault(0);

    var messages = await dbContext.Messages
        .AsNoTracking()
        .Where(message => message.Room == normalizedRoom)
        .OrderBy(message => message.CreatedAtUtc)
        .Skip(normalizedOffset)
        .Take(normalizedLimit)
        .Select(message => new MessageResponse(
            message.Id,
            message.SenderId,
            message.SenderNameSnapshot,
            message.Room,
            message.Content,
            message.CreatedAtUtc))
        .ToListAsync(cancellationToken);

    return Results.Ok(messages);
});

app.Run();

static MessageResponse ToResponse(MessageEntity message) =>
    new(message.Id, message.SenderId, message.SenderNameSnapshot, message.Room, message.Content, message.CreatedAtUtc);

public partial class Program;
