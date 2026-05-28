using Chat.Auth.Api.Services;
using Chat.Contracts;

var builder = WebApplication.CreateBuilder(args);

var httpPort = builder.Configuration.GetValue("AUTH_SERVICE_HTTP_PORT", 8001);
builder.WebHost.UseUrls($"http://0.0.0.0:{httpPort}");

builder.Services.Configure<JwtOptions>(options =>
{
    options.SecretKey = builder.Configuration["JWT_SECRET_KEY"] ?? "dev-secret-change-me-at-least-32-bytes";
    options.Issuer = builder.Configuration["JWT_ISSUER"] ?? "chat-auth";
    options.Audience = builder.Configuration["JWT_AUDIENCE"] ?? "chat-bff";
    options.ExpirationMinutes = builder.Configuration.GetValue("JWT_EXPIRATION_MINUTES", 60);
});

var userServiceBaseUrl = builder.Configuration["USER_SERVICE_BASE_URL"] ?? "http://localhost:8002";
builder.Services.AddHttpClient("user-service", client => client.BaseAddress = new Uri(userServiceBaseUrl));
builder.Services.AddSingleton<AccessTokenFactory>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/login", async (
    LoginRequest request,
    IHttpClientFactory httpClientFactory,
    AccessTokenFactory accessTokenFactory,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { detail = "Username and password are required." });
    }

    var client = httpClientFactory.CreateClient("user-service");
    var response = await client.GetAsync($"/internal/users/by-username/{Uri.EscapeDataString(request.Username.Trim())}", cancellationToken);

    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Results.Unauthorized();
    }

    if (!response.IsSuccessStatusCode)
    {
        return Results.StatusCode((int)response.StatusCode);
    }

    var payload = await response.Content.ReadFromJsonAsync<InternalUserLookupResponse>(cancellationToken: cancellationToken);
    if (payload is null || !PasswordHashing.Verify(payload.PasswordHash, request.Password))
    {
        return Results.Unauthorized();
    }

    var loginResponse = accessTokenFactory.Create(payload);
    return Results.Ok(loginResponse);
});

app.Run();

public partial class Program;
