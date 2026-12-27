namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// کدهای استاندارد خطاهای احراز هویت موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.2 - Password Authentication
    /// </summary>
    public enum AuthenticationErrorCode
    {
        // General
        InvalidRequest = 1000,

        // Password Authentication
        InvalidCredentials = 1100,
        AccountLocked = 1101,
        AccountDisabled = 1102,
        AccessDenied = 1103,
        AuthenticationNotAllowed = 1104,

        // OTP Authentication
        InvalidOtp = 1200,
        OtpChallengeExpired = 1201,
        OtpChallengeConsumed = 1202,
        OtpAttemptsExceeded = 1203,
        OtpRateLimitExceeded = 1204,

        // Token Management
        InvalidAccessToken = 1300,
        InvalidRefreshToken = 1301,
        RefreshTokenExpired = 1302,
        RefreshTokenRevoked = 1303,
        RefreshTokenReuseDetected = 1304,

        // Session Management
        InvalidSession = 1400,
        SessionExpired = 1401,
        SessionRevoked = 1402,
        DeviceMismatch = 1403,

        // Security
        SecurityStampChanged = 1500,

        // Internal Error
        InternalError = 1900
    }
}
