using System.ComponentModel.DataAnnotations;

namespace TicketTracker.Api.Auth;

// The one demo user. Both values come from configuration (environment variables or
// user-secrets), never from code.
public class AuthOptions
{
    [Required]
    public string Username { get; set; } = "";

    // Output of the PasswordHasher tool, not the plain password.
    [Required]
    public string PasswordHash { get; set; } = "";
}

public class JwtOptions
{
    [Required, MinLength(32)]
    public string Secret { get; set; } = "";

    [Range(1, 24 * 60)]
    public int ExpireMinutes { get; set; } = 60;
}
