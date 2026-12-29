namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - Verified OTP Authentication Context
    ///
    /// Internal context for transactional mobile session creation.
    ///
    /// Does not contain the OTP code or cryptographic hashes.
    /// </summary>
    public sealed class MobileOtpVerifiedContext
    {
        // =====================================================
        // Constructor
        // =====================================================

        internal MobileOtpVerifiedContext(
            string userId,
            string deviceId,
            string? deviceName,
            string? appVersion,
            string requestIp,
            string? userAgent,
            DateTime verifiedAtUtc)
        {
            UserId = userId;

            DeviceId = deviceId;

            DeviceName = deviceName;

            AppVersion = appVersion;

            RequestIp = requestIp;

            UserAgent = userAgent;

            VerifiedAtUtc = verifiedAtUtc;
        }


        // =====================================================
        // Verified User
        // =====================================================

        public string UserId { get; }


        // =====================================================
        // Device Information
        // =====================================================

        public string DeviceId { get; }

        public string? DeviceName { get; }

        public string? AppVersion { get; }


        // =====================================================
        // Network Information
        // =====================================================

        public string RequestIp { get; }

        public string? UserAgent { get; }


        // =====================================================
        // Verification Information
        // =====================================================

        public DateTime VerifiedAtUtc { get; }

        public bool IsOtpLogin => true;

        public string ClientType => "Mobile";
    }
}
