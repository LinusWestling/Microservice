using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Chat.Contracts;
using Chat.User.Api.Data;
using Chat.User.Api.Grpc;

var builder = WebApplication.CreateBuilder(args);

var httpPort = builder.Configuration.GetValue("USER_SERVICE_HTTP_PORT", 8002);
var grpcPort = builder.Configuration.GetValue("USER_SERVICE_GRPC_PORT", 50051);
var connectionString =
    builder.Configuration["USER_DATABASE_URL"] ??
    builder.Configuration.GetConnectionString("UserDb") ??
    "Host=localhost;Port=5433;Database=userdb;Username=chat;Password=chat";

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(httpPort, listenOptions => listenOptions.Protocols = HttpProtocols.Http1);
    options.ListenAnyIP(grpcPort, listenOptions => listenOptions.Protocols = HttpProtocols.Http2);
});

builder.Services.AddDbContext<UserDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddGrpc();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<UserDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/users", async (CreateUserRequest request, UserDbContext dbContext, CancellationToken cancellationToken) =>
{
    var username = request.Username.Trim();
    var displayName = request.DisplayName.Trim();

    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { detail = "Username, display name, and password are required." });
    }

    var exists = await dbContext.Users.AnyAsync(user => user.Username == username, cancellationToken);
    if (exists)
    {
        return Results.Conflict(new { detail = "Username already exists." });
    }

    var now = DateTime.UtcNow;
    var user = new UserEntity
    {
        Id = Guid.NewGuid(),
        Username = username,
        DisplayName = displayName,
        PasswordHash = PasswordHashing.Hash(request.Password),
        CreatedAtUtc = now,
        UpdatedAtUtc = now
    };

    dbContext.Users.Add(user);
    await dbContext.SaveChangesAsync(cancellationToken);

    return Results.Created($"/users/{user.Id}", ToUserResponse(user));
});

app.MapGet("/users/{userId:guid}", async (Guid userId, UserDbContext dbContext, CancellationToken cancellationToken) =>
{
    var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
    return user is null
        ? Results.NotFound(new { detail = "User not found." })
        : Results.Ok(ToUserResponse(user));
});

app.MapPut("/users/{userId:guid}", async (Guid userId, UpdateUserRequest request, UserDbContext dbContext, CancellationToken cancellationToken) =>
{
    var user = await dbContext.Users.FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
    if (user is null)
    {
        return Results.NotFound(new { detail = "User not found." });
    }

    if (!string.IsNullOrWhiteSpace(request.Username))
    {
        var normalizedUsername = request.Username.Trim();
        var duplicate = await dbContext.Users.AnyAsync(
            candidate => candidate.Id != userId && candidate.Username == normalizedUsername,
            cancellationToken);

        if (duplicate)
        {
            return Results.Conflict(new { detail = "Username already exists." });
        }

        user.Username = normalizedUsername;
    }

    if (!string.IsNullOrWhiteSpace(request.DisplayName))
    {
        user.DisplayName = request.DisplayName.Trim();
    }

    if (!string.IsNullOrWhiteSpace(request.Password))
    {
        user.PasswordHash = PasswordHashing.Hash(request.Password);
    }

    user.UpdatedAtUtc = DateTime.UtcNow;
    await dbContext.SaveChangesAsync(cancellationToken);

    return Results.Ok(ToUserResponse(user));
});

app.MapDelete("/users/{userId:guid}", async (Guid userId, UserDbContext dbContext, CancellationToken cancellationToken) =>
{
    var user = await dbContext.Users.FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
    if (user is null)
    {
        return Results.NotFound(new { detail = "User not found." });
    }

    dbContext.Users.Remove(user);
    await dbContext.SaveChangesAsync(cancellationToken);
    return Results.NoContent();
});

app.MapGet("/internal/users/by-username/{username}", async (string username, UserDbContext dbContext, CancellationToken cancellationToken) =>
{
    var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Username == username, cancellationToken);
    return user is null
        ? Results.NotFound(new { detail = "User not found." })
        : Results.Ok(new InternalUserLookupResponse(
            user.Id,
            user.Username,
            user.DisplayName,
            user.PasswordHash,
            user.CreatedAtUtc,
            user.UpdatedAtUtc));
});

app.MapGrpcService<UserProfileGrpcService>();

app.Run();

static UserResponse ToUserResponse(UserEntity user) =>
    new(user.Id, user.Username, user.DisplayName, user.CreatedAtUtc, user.UpdatedAtUtc);

public partial class Program;
