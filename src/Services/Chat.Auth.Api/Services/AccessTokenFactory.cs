using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Chat.Contracts;

namespace Chat.Auth.Api.Services;

public sealed class AccessTokenFactory(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _jwtOptions = options.Value;

    public LoginResponse Create(InternalUserLookupResponse user)
    {
        var issuedAt = DateTime.UtcNow;
        var expiresAt = issuedAt.AddMinutes(_jwtOptions.ExpirationMinutes);

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SecretKey)),
            SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtClaimNames.UserId, user.Id.ToString()),
            new(JwtClaimNames.Username, user.Username),
            new(JwtClaimNames.DisplayName, user.DisplayName),
            new(JwtClaimNames.Role, "user"),
            new(JwtRegisteredClaimNames.Iat, JwtEpoch(issuedAt), ClaimValueTypes.Integer64)
        };

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            notBefore: issuedAt,
            expires: expiresAt,
            signingCredentials: credentials);

        var serializedToken = new JwtSecurityTokenHandler().WriteToken(token);

        return new LoginResponse(
            serializedToken,
            "Bearer",
            (int)(expiresAt - issuedAt).TotalSeconds,
            new LoginUserResponse(user.Id, user.Username, user.DisplayName));
    }

    private static string JwtEpoch(DateTime value) =>
        new DateTimeOffset(value).ToUnixTimeSeconds().ToString();
}
