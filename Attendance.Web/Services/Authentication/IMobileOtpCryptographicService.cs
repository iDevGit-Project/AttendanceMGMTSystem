namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.6 - OTP Cryptographic Service Contract
    /// </summary>
    public interface IMobileOtpCryptographicService
    {
        // =====================================================
        // Generate Secure Challenge Identifier
        // =====================================================

        string GenerateChallengeId();


        // =====================================================
        // Generate Secure OTP Code
        // =====================================================

        string GenerateCode();


        // =====================================================
        // Validate Challenge Identifier
        // =====================================================

        bool IsValidChallengeId(string? challengeId);


        // =====================================================
        // Validate OTP Code Format
        // =====================================================

        bool IsValidCode(string? code);


        // =====================================================
        // Compute Phone Number HMAC-SHA256 Hash
        // =====================================================

        string ComputePhoneNumberHash(
            string normalizedPhoneNumber
        );


        // =====================================================
        // Compute Challenge-Bound OTP HMAC-SHA256 Hash
        // =====================================================

        string ComputeCodeHash(
            string challengeId,
            string code
        );


        // =====================================================
        // Verify OTP Hash using Fixed-Time Comparison
        // =====================================================

        bool VerifyCodeHash(
            string? challengeId,
            string? code,
            string? expectedHash
        );
    }
}