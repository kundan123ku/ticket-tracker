using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TicketTracker.Api.Auth;
using TicketTracker.Api.Dtos;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    IOptions<AuthOptions> authOptions,
    IPasswordHasher<string> hasher,
    TokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    public ActionResult<TokenResponse> Login(LoginRequest request)
    {
        var user = authOptions.Value;

        // Both checks always run, so the response time does not reveal
        // whether the username or the password was wrong.
        var passwordOk = hasher.VerifyHashedPassword(request.Username, user.PasswordHash, request.Password)
            != PasswordVerificationResult.Failed;
        var usernameOk = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(request.Username), Encoding.UTF8.GetBytes(user.Username));

        if (!passwordOk || !usernameOk)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Incorrect username or password");
        }

        return new TokenResponse(tokens.CreateToken(user.Username));
    }
}
