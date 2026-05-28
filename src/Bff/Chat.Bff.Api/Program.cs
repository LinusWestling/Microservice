using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Chat.Contracts;

var builder = WebApplication.CreateBuilder(args);

var httpPort = builder.Configuration.GetValue("BFF_HTTP_PORT", 8000);
builder.WebHost.UseUrls($"http://0.0.0.0:{httpPort}");

var jwtOptions = new JwtOptions
{
    SecretKey = builder.Configuration["JWT_SECRET_KEY"] ?? "dev-secret-change-me-at-least-32-bytes",
    Issuer = builder.Configuration["JWT_ISSUER"] ?? "chat-auth",
    Audience = builder.Configuration["JWT_AUDIENCE"] ?? "chat-bff",
    ExpirationMinutes = builder.Configuration.GetValue("JWT_EXPIRATION_MINUTES", 60)
};

builder.Services.AddSingleton(jwtOptions);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddHttpClient("auth-service", client =>
    client.BaseAddress = new Uri(builder.Configuration["AUTH_SERVICE_BASE_URL"] ?? "http://localhost:8001"));
builder.Services.AddHttpClient("user-service", client =>
    client.BaseAddress = new Uri(builder.Configuration["USER_SERVICE_BASE_URL"] ?? "http://localhost:8002"));
builder.Services.AddHttpClient("message-service", client =>
    client.BaseAddress = new Uri(builder.Configuration["MESSAGE_SERVICE_BASE_URL"] ?? "http://localhost:8003"));

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/users", async (
    CreateUserRequest request,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var client = httpClientFactory.CreateClient("user-service");
    var response = await client.PostAsJsonAsync("/users", request, cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
});

app.MapGet("/api/users/{userId:guid}", async (
    Guid userId,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var client = httpClientFactory.CreateClient("user-service");
    var response = await client.GetAsync($"/users/{userId}", cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
}).RequireAuthorization();

app.MapPut("/api/users/{userId:guid}", async (
    Guid userId,
    UpdateUserRequest request,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var client = httpClientFactory.CreateClient("user-service");
    var response = await client.PutAsJsonAsync($"/users/{userId}", request, cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
}).RequireAuthorization();

app.MapDelete("/api/users/{userId:guid}", async (
    Guid userId,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var client = httpClientFactory.CreateClient("user-service");
    var response = await client.DeleteAsync($"/users/{userId}", cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
}).RequireAuthorization();

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var client = httpClientFactory.CreateClient("auth-service");
    var response = await client.PostAsJsonAsync("/login", request, cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
});

app.MapPost("/api/messages", async (
    CreateMessageRequest request,
    ClaimsPrincipal user,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    if (!user.TryGetUserId(out var senderId))
    {
        return Results.Json(new { detail = "Authenticated user id not found in token." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var client = httpClientFactory.CreateClient("message-service");
    var username = user.FindFirstValue(JwtClaimNames.Username) ?? string.Empty;
    var displayName = user.FindFirstValue(JwtClaimNames.DisplayName) ?? username;

    var messageRequest = new HttpRequestMessage(HttpMethod.Post, "/messages")
    {
        Content = JsonContent.Create(request)
    };
    messageRequest.Headers.Add("X-User-Id", senderId.ToString());
    messageRequest.Headers.Add("X-Username", username);
    messageRequest.Headers.Add("X-Display-Name", displayName);

    var response = await client.SendAsync(messageRequest, cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
}).RequireAuthorization();

app.MapGet("/api/messages", async (
    string? room,
    int? limit,
    int? offset,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var normalizedRoom = string.IsNullOrWhiteSpace(room) ? "general" : Uri.EscapeDataString(room);
    var normalizedLimit = limit.GetValueOrDefault(50);
    var normalizedOffset = offset.GetValueOrDefault(0);
    var client = httpClientFactory.CreateClient("message-service");
    var response = await client.GetAsync($"/messages?room={normalizedRoom}&limit={normalizedLimit}&offset={normalizedOffset}", cancellationToken);
    return await ToProxyResultAsync(response, cancellationToken);
}).RequireAuthorization();

app.MapFallbackToFile("index.html");

app.Run();

static async Task<IResult> ToProxyResultAsync(HttpResponseMessage response, CancellationToken cancellationToken)
{
    if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
    {
        return Results.NoContent();
    }

    var body = await response.Content.ReadAsStringAsync(cancellationToken);
    var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";
    return Results.Content(body, contentType, statusCode: (int)response.StatusCode);
}

public partial class Program;
