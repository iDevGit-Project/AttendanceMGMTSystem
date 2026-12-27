using Attendance.Data.Identity;
using Attendance.Web.Services.DateTimes;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// سرویس مرکزی تولید Access Token و Refresh Token.
    ///
    /// Attendance-Mobile v1.0
    /// API-02.2 - JWT Token Service
    /// </summary>
    public sealed class JwtTokenService : IJwtTokenService
    {
        // =====================================================
        // Constants
        // =====================================================

        private const int MinimumSigningKeyBytes = 32;

        private const int RefreshTokenSizeBytes = 32;

        // =====================================================
        // Dependencies
        // =====================================================

        private readonly JwtSettings _jwtSettings;

        private readonly IDateTimeService _dateTimeService;

        private readonly SigningCredentials _signingCredentials;

        // =====================================================
        // Constructor
        // =====================================================

        public JwtTokenService(
            IOptions<JwtSettings> jwtOptions,
            IDateTimeService dateTimeService)
        {
            ArgumentNullException.ThrowIfNull(jwtOptions);

            _jwtSettings = jwtOptions.Value;

            _dateTimeService = dateTimeService
                ?? throw new ArgumentNullException(
                    nameof(dateTimeService));

            // =================================================
            // JWT Configuration Validation
            // =================================================

            if (string.IsNullOrWhiteSpace(_jwtSettings.Issuer) ||
                string.IsNullOrWhiteSpace(_jwtSettings.Audience) ||
                string.IsNullOrWhiteSpace(_jwtSettings.SecretKey))
            {
                throw new InvalidOperationException(
                    "JWT configuration is incomplete.");
            }

            if (_jwtSettings.AccessTokenExpirationMinutes
                    is < 1 or > 60 ||
                _jwtSettings.RefreshTokenExpirationDays
                    is < 1 or > 30)
            {
                throw new InvalidOperationException(
                    "JWT lifetime configuration is invalid.");
            }

            // =================================================
            // Decode Base64 Signing Key
            // =================================================

            byte[] signingKeyBytes;

            try
            {
                signingKeyBytes =
                    Convert.FromBase64String(
                        _jwtSettings.SecretKey);
            }
            catch (FormatException)
            {
                throw new InvalidOperationException(
                    "JWT signing key must be a valid Base64 value.");
            }

            if (signingKeyBytes.Length < MinimumSigningKeyBytes)
            {
                throw new InvalidOperationException(
                    "JWT signing key must contain at least 256 bits.");
            }

            // =================================================
            // Signing Credentials - HS256
            // =================================================

            var securityKey =
                new SymmetricSecurityKey(signingKeyBytes);

            _signingCredentials =
                new SigningCredentials(
                    securityKey,
                    SecurityAlgorithms.HmacSha256);
        }

        // =====================================================
        // Generate Access Token
        // =====================================================

        public AccessTokenResult GenerateAccessToken(
            AppUser user,
            IEnumerable<string> roles,
            long sessionId)
        {
            ArgumentNullException.ThrowIfNull(user);

            ArgumentNullException.ThrowIfNull(roles);

            // =================================================
            // User Validation
            // =================================================

            if (string.IsNullOrWhiteSpace(user.Id))
            {
                throw new ArgumentException(
                    "User identifier is required.",
                    nameof(user));
            }

            if (string.IsNullOrWhiteSpace(user.UserName))
            {
                throw new ArgumentException(
                    "Username is required.",
                    nameof(user));
            }

            if (!user.IsActive)
            {
                throw new InvalidOperationException(
                    "Cannot generate a token for an inactive user.");
            }

            if (sessionId <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sessionId),
                    "A valid session identifier is required.");
            }

            // =================================================
            // Token Lifetime - UTC
            // =================================================

            var issuedAtUtc =
                _dateTimeService.UtcNow;

            var expiresAtUtc =
                issuedAtUtc.AddMinutes(
                    _jwtSettings.AccessTokenExpirationMinutes);

            var expiresInSeconds =
                checked(
                    _jwtSettings.AccessTokenExpirationMinutes * 60);

            // =================================================
            // Standard JWT Claims
            // =================================================

            var claims = new List<Claim>
            {
                // User Identifier
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    user.Id),

                // Username
                new Claim(
                    "name",
                    user.UserName),

                // Unique Token Identifier
                new Claim(
                    JwtRegisteredClaimNames.Jti,
                    Guid.NewGuid().ToString("N")),

                // Session Identifier
                new Claim(
                    "sid",
                    sessionId.ToString(
                        CultureInfo.InvariantCulture)),

                // Issued At - Unix Timestamp
                new Claim(
                    JwtRegisteredClaimNames.Iat,
                    new DateTimeOffset(issuedAtUtc)
                        .ToUnixTimeSeconds()
                        .ToString(CultureInfo.InvariantCulture),
                    ClaimValueTypes.Integer64)
            };

            // =================================================
            // User Role Claims
            // =================================================

            foreach (var role in roles
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal))
            {
                claims.Add(
                    new Claim("role", role));
            }

            // =================================================
            // Create Signed JWT
            // =================================================

            var jwtToken = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                notBefore: issuedAtUtc,
                expires: expiresAtUtc,
                signingCredentials: _signingCredentials);

            // =================================================
            // Serialize JWT
            // =================================================

            var tokenHandler =
                new JwtSecurityTokenHandler();

            var accessToken =
                tokenHandler.WriteToken(jwtToken);

            // =================================================
            // Return Result
            // =================================================

            return new AccessTokenResult(
                Token: accessToken,
                IssuedAtUtc: issuedAtUtc,
                ExpiresAtUtc: expiresAtUtc,
                ExpiresInSeconds: expiresInSeconds);
        }

        // =====================================================
        // Generate Refresh Token
        // =====================================================

        public RefreshTokenResult GenerateRefreshToken()
        {
            // =================================================
            // Cryptographically Secure Random Token
            // =================================================

            var tokenBytes =
                RandomNumberGenerator.GetBytes(
                    RefreshTokenSizeBytes);

            string refreshToken;

            try
            {
                // Base64Url encoding
                // Suitable for JSON and HTTP transport.
                refreshToken =
                    Base64UrlEncoder.Encode(tokenBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    tokenBytes);
            }

            // =================================================
            // Hash Refresh Token
            // =================================================

            var tokenHash =
                HashRefreshToken(refreshToken);

            // =================================================
            // Refresh Token Lifetime - UTC
            // =================================================

            var createdAtUtc =
                _dateTimeService.UtcNow;

            var expiresAtUtc =
                createdAtUtc.AddDays(
                    _jwtSettings.RefreshTokenExpirationDays);

            // =================================================
            // Return Result
            // =================================================

            return new RefreshTokenResult(
                Token: refreshToken,
                TokenHash: tokenHash,
                CreatedAtUtc: createdAtUtc,
                ExpiresAtUtc: expiresAtUtc);
        }

        // =====================================================
        // Hash Refresh Token - SHA256
        // =====================================================

        public string HashRefreshToken(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new ArgumentException(
                    "Refresh token is required.",
                    nameof(refreshToken));
            }

            var tokenBytes =
                Encoding.UTF8.GetBytes(refreshToken);

            try
            {
                var hashBytes =
                    SHA256.HashData(tokenBytes);

                // SHA256 = 32 Bytes = 64 Hex Characters
                return Convert.ToHexString(hashBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    tokenBytes);
            }
        }
    }
}
