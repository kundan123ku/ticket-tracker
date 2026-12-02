using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TicketTracker.Api.Auth;

public class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private const string Issuer = "ticket-tracker";
    private const string Audience = "ticket-tracker-web";

    public string CreateToken(string username)
    {
        var jwt = options.Value;
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity([new("sub", username)]),
            Issuer = Issuer,
            Audience = Audience,
            Expires = clock.GetUtcNow().UtcDateTime.AddMinutes(jwt.ExpireMinutes),
            SigningCredentials = new SigningCredentials(Key(jwt), SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    // The same settings are used to check every incoming token (see Program.cs).
    public static TokenValidationParameters ValidationParameters(JwtOptions jwt) => new()
    {
        IssuerSigningKey = Key(jwt),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        ClockSkew = TimeSpan.Zero // an expired token is rejected right away
    };

    private static SymmetricSecurityKey Key(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.Secret));
}
