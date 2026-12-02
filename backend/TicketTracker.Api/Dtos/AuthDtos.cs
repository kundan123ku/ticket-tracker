using System.ComponentModel.DataAnnotations;

namespace TicketTracker.Api.Dtos;

public class LoginRequest
{
    [Required]
    public string Username { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public record TokenResponse(string AccessToken, string TokenType = "bearer");
