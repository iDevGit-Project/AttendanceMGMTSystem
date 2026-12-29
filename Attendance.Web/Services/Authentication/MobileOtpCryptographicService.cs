using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.6 - OTP Cryptographic Service
    ///
    /// Secure Random Generation
    /// HMAC-SHA256
    /// Fixed-Time Hash Comparison
    /// </summary>
    public sealed class MobileOtpCryptographicService
        : IMobileOtpCryptographicService, IDisposable
    {
        // =====================================================
        // Cryptographic Constants
        // =====================================================

        private const int SecretKeySize = 32;

        private const int ChallengeRandomBytes = 32;

        private const int ChallengeIdLength = 43;

        private const int OtpCodeLength = 6;

        private const int HashHexLength = 64;


        // =====================================================
        // HMAC Domain Separation
        //
        // تفکیک دامنه هش شماره موبایل از هش رمز OTP
        // =====================================================

        private const string PhoneHashDomain =
            "Attendance.MobileOtp.Phone.v1:";

        private const string CodeHashDomain =
            "Attendance.MobileOtp.Code.v1:";


        // =====================================================
        // Private Fields
        // =====================================================

        private readonly byte[] _secretKey;

        private bool _disposed;


        // =====================================================
        // Constructor
        // =====================================================

        public MobileOtpCryptographicService(
            IOptions<MobileOtpSettings> options)
        {
            ArgumentNullException.ThrowIfNull(options);

            var settings = options.Value;


            // -------------------------------------------------
            // Validate OTP Code Length
            // -------------------------------------------------

            if (settings.CodeLength != OtpCodeLength)
            {
                throw new InvalidOperationException(
                    "Mobile OTP code length must be exactly 6 digits."
                );
            }


            // -------------------------------------------------
            // Validate Independent OTP Secret Key
            // -------------------------------------------------

            var secretKey = new byte[SecretKeySize];

            if (string.IsNullOrWhiteSpace(settings.SecretKey) ||

                !Convert.TryFromBase64String(
                    settings.SecretKey,
                    secretKey,
                    out var bytesWritten) ||

                bytesWritten != SecretKeySize)
            {
                CryptographicOperations.ZeroMemory(secretKey);

                throw new InvalidOperationException(
                    "MobileOtpSettings:SecretKey must contain " +
                    "exactly 32 Base64-encoded bytes."
                );
            }

            _secretKey = secretKey;
        }


        // =====================================================
        // 1. Generate Secure Challenge Identifier
        //
        // 32 Random Bytes
        // Base64Url Without Padding
        // 43 Characters
        // =====================================================

        public string GenerateChallengeId()
        {
            EnsureNotDisposed();

            var randomBytes =
                RandomNumberGenerator.GetBytes(
                    ChallengeRandomBytes
                );

            try
            {
                return WebEncoders.Base64UrlEncode(
                    randomBytes
                );
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    randomBytes
                );
            }
        }


        // =====================================================
        // 2. Generate Secure Six-Digit OTP
        //
        // Valid Range:
        // 000000 - 999999
        //
        // حفظ صفرهای ابتدایی رمز
        // =====================================================

        public string GenerateCode()
        {
            EnsureNotDisposed();

            var randomNumber =
                RandomNumberGenerator.GetInt32(
                    0,
                    1_000_000
                );

            return randomNumber.ToString(
                "D6",
                CultureInfo.InvariantCulture
            );
        }


        // =====================================================
        // 3. Validate Challenge Identifier
        // =====================================================

        public bool IsValidChallengeId(
            string? challengeId)
        {
            if (string.IsNullOrEmpty(challengeId) ||
                challengeId.Length != ChallengeIdLength)
            {
                return false;
            }


            // -------------------------------------------------
            // Validate Base64Url Characters
            // -------------------------------------------------

            foreach (var character in challengeId)
            {
                var isUppercase =
                    character >= 'A' &&
                    character <= 'Z';

                var isLowercase =
                    character >= 'a' &&
                    character <= 'z';

                var isDigit =
                    character >= '0' &&
                    character <= '9';

                var isBase64UrlSymbol =
                    character == '-' ||
                    character == '_';

                if (!isUppercase &&
                    !isLowercase &&
                    !isDigit &&
                    !isBase64UrlSymbol)
                {
                    return false;
                }
            }


            // -------------------------------------------------
            // Validate Canonical Base64Url Encoding
            //
            // For an unpadded encoding of 32 bytes,
            // the final character has two zero padding bits.
            // -------------------------------------------------

            const string validFinalCharacters =
                "AEIMQUYcgkosw048";

            return validFinalCharacters.IndexOf(
                challengeId[^1]
            ) >= 0;
        }


        // =====================================================
        // 4. Validate OTP Code Format
        //
        // Exactly Six ASCII Digits
        // =====================================================

        public bool IsValidCode(string? code)
        {
            if (string.IsNullOrEmpty(code) ||
                code.Length != OtpCodeLength)
            {
                return false;
            }

            foreach (var character in code)
            {
                if (character < '0' ||
                    character > '9')
                {
                    return false;
                }
            }

            return true;
        }


        // =====================================================
        // 5. Compute Phone Number Hash
        //
        // Input: Normalized Iranian Mobile Number
        // Format: 09xxxxxxxxx
        //
        // Output: 64 Uppercase Hex Characters
        // =====================================================

        public string ComputePhoneNumberHash(
            string normalizedPhoneNumber)
        {
            EnsureNotDisposed();

            if (!IsValidNormalizedPhoneNumber(
                normalizedPhoneNumber))
            {
                throw new ArgumentException(
                    "The normalized mobile number is invalid.",
                    nameof(normalizedPhoneNumber)
                );
            }


            // -------------------------------------------------
            // Domain-Separated HMAC Payload
            // -------------------------------------------------

            var payload =
                PhoneHashDomain +
                normalizedPhoneNumber;

            return ComputeHmacHex(payload);
        }


        // =====================================================
        // 6. Compute OTP Code Hash
        //
        // OTP is cryptographically bound to its ChallengeId.
        // =====================================================

        public string ComputeCodeHash(
            string challengeId,
            string code)
        {
            EnsureNotDisposed();

            if (!IsValidChallengeId(challengeId))
            {
                throw new ArgumentException(
                    "The challenge identifier is invalid.",
                    nameof(challengeId)
                );
            }

            if (!IsValidCode(code))
            {
                throw new ArgumentException(
                    "The OTP code format is invalid.",
                    nameof(code)
                );
            }


            // -------------------------------------------------
            // Domain-Separated Challenge-Bound Payload
            // -------------------------------------------------

            var payload = BuildCodePayload(
                challengeId,
                code
            );

            return ComputeHmacHex(payload);
        }


        // =====================================================
        // 7. Verify OTP Hash
        //
        // Fixed-Time Cryptographic Comparison
        // =====================================================

        public bool VerifyCodeHash(
            string? challengeId,
            string? code,
            string? expectedHash)
        {
            EnsureNotDisposed();


            // -------------------------------------------------
            // Validate Input Formats
            // -------------------------------------------------

            if (!IsValidChallengeId(challengeId) ||
                !IsValidCode(code) ||
                !IsValidUppercaseHexHash(expectedHash))
            {
                return false;
            }


            // -------------------------------------------------
            // Convert Stored Hexadecimal Hash to Bytes
            // -------------------------------------------------

            var expectedBytes =
                Convert.FromHexString(expectedHash!);

            try
            {
                // ---------------------------------------------
                // Compute Actual OTP Hash
                // ---------------------------------------------

                var payload = BuildCodePayload(
                    challengeId!,
                    code!
                );

                var actualBytes =
                    ComputeHmacBytes(payload);

                try
                {
                    // -----------------------------------------
                    // Fixed-Time Comparison
                    // -----------------------------------------

                    return CryptographicOperations
                        .FixedTimeEquals(
                            actualBytes,
                            expectedBytes
                        );
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(
                        actualBytes
                    );
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    expectedBytes
                );
            }
        }


        // =====================================================
        // 8. Build Challenge-Bound OTP Payload
        // =====================================================

        private static string BuildCodePayload(
            string challengeId,
            string code)
        {
            return CodeHashDomain +
                   challengeId +
                   ":" +
                   code;
        }


        // =====================================================
        // 9. Compute HMAC-SHA256 Bytes
        // =====================================================

        private byte[] ComputeHmacBytes(
            string payload)
        {
            EnsureNotDisposed();

            var payloadBytes =
                Encoding.UTF8.GetBytes(payload);

            try
            {
                using var hmac =
                    new HMACSHA256(_secretKey);

                return hmac.ComputeHash(
                    payloadBytes
                );
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    payloadBytes
                );
            }
        }


        // =====================================================
        // 10. Convert HMAC-SHA256 to Uppercase Hexadecimal
        // =====================================================

        private string ComputeHmacHex(
            string payload)
        {
            var hashBytes =
                ComputeHmacBytes(payload);

            try
            {
                return Convert.ToHexString(
                    hashBytes
                );
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    hashBytes
                );
            }
        }


        // =====================================================
        // 11. Validate Normalized Iranian Mobile Number
        //
        // Format: 09xxxxxxxxx
        // Exactly 11 ASCII Digits
        // =====================================================

        private static bool IsValidNormalizedPhoneNumber(
            string? phoneNumber)
        {
            if (string.IsNullOrEmpty(phoneNumber) ||
                phoneNumber.Length != 11)
            {
                return false;
            }

            if (!phoneNumber.StartsWith(
                "09",
                StringComparison.Ordinal))
            {
                return false;
            }

            foreach (var character in phoneNumber)
            {
                if (character < '0' ||
                    character > '9')
                {
                    return false;
                }
            }

            return true;
        }


        // =====================================================
        // 12. Validate Uppercase SHA-256 Hexadecimal Hash
        // =====================================================

        private static bool IsValidUppercaseHexHash(
            string? hash)
        {
            if (string.IsNullOrEmpty(hash) ||
                hash.Length != HashHexLength)
            {
                return false;
            }

            foreach (var character in hash)
            {
                var isDigit =
                    character >= '0' &&
                    character <= '9';

                var isUppercaseHex =
                    character >= 'A' &&
                    character <= 'F';

                if (!isDigit &&
                    !isUppercaseHex)
                {
                    return false;
                }
            }

            return true;
        }


        // =====================================================
        // 13. Validate Service Lifetime
        // =====================================================

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(MobileOtpCryptographicService)
                );
            }
        }


        // =====================================================
        // 14. Dispose Cryptographic Resources
        //
        // پاکسازی آرایه بایتی کلید متعلق به این سرویس
        // =====================================================

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            CryptographicOperations.ZeroMemory(
                _secretKey
            );

            _disposed = true;

            GC.SuppressFinalize(this);
        }
    }
}
