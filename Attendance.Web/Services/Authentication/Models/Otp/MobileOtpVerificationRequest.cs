namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - OTP Verification Request
    ///
    /// Internal verification request model.
    /// Not intended for direct API model binding.
    /// </summary>
    public sealed class MobileOtpVerificationRequest
    {
        // =====================================================
        // Mobile Phone Number
        // =====================================================

        public string PhoneNumber { get; init; }
            = string.Empty;


        // =====================================================
        // Challenge Identifier
        // =====================================================

        public string ChallengeId { get; init; }
            = string.Empty;


        // =====================================================
        // OTP Code
        //
        // Sensitive information.
        // Must never be logged or persisted in plaintext.
        // =====================================================

        public string Code { get; init; }
            = string.Empty;


        // =====================================================
        // Mobile Device Information
        // =====================================================

        public string DeviceId { get; init; }
            = string.Empty;

        public string? DeviceName { get; init; }

        public string? AppVersion { get; init; }


        // =====================================================
        // Network Information
        //
        // RequestIp and UserAgent must be populated
        // by the server, not directly by the client DTO.
        // =====================================================

        public string RequestIp { get; init; }
            = string.Empty;

        public string? UserAgent { get; init; }
    }
}