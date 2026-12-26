using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace VetClinic.Infrastructure.Auth;

internal sealed class JwtSettings
{
    public const string Issuer = "vet-clinic";
    public const string Audience = "vet-clinic";

    /// <summary>One working day. There are no refresh tokens.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    // HMAC-SHA256 needs a key of at least 256 bits.
    private const int MinimumKeyBytes = 32;

    private JwtSettings(SymmetricSecurityKey signingKey) => SigningKey = signingKey;

    public SymmetricSecurityKey SigningKey { get; }

    public static JwtSettings From(IConfiguration configuration)
    {
        var key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < MinimumKeyBytes)
        {
            throw new InvalidOperationException(
                $"The token signing key is missing or too short. Set the Jwt__SigningKey environment variable to at least {MinimumKeyBytes} characters (see .env.example).");
        }

        return new JwtSettings(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)));
    }
}
