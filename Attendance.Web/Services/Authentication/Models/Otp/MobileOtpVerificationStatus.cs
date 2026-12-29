namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - OTP Verification Status
    ///
    /// Internal verification status.
    /// Must not be exposed directly through a public API.
    /// </summary>
    public enum MobileOtpVerificationStatus
    {
        // =====================================================
        // Default State
        // =====================================================

        Unknown = 0,

        Success = 1,


        // =====================================================
        // Input Validation
        // =====================================================

        InvalidPhoneNumber = 10,

        InvalidChallengeId = 11,

        InvalidOtpCodeFormat = 12,

        InvalidDeviceId = 13,

        InvalidRequestIp = 14,

        InvalidClientMetadata = 15,


        // =====================================================
        // Challenge Validation
        // =====================================================

        ChallengeNotFound = 20,

        ChallengeExpired = 21,

        ChallengeConsumed = 22,

        ChallengeRevoked = 23,

        ChallengeAttemptsExceeded = 24,

        ChallengeDeviceMismatch = 25,

        ChallengePhoneMismatch = 26,

        ChallengeConflict = 27,


        // =====================================================
        // OTP Verification
        // =====================================================

        InvalidOtpCode = 30,

        PhoneVerificationLimitExceeded = 31,

        IpVerificationLimitExceeded = 32,


        // =====================================================
        // Account Security
        // =====================================================

        UserNotFound = 40,

        UserInactive = 41,

        UserLockedOut = 42,

        UserNotAllowed = 43,

        PhoneNumberNotConfirmed = 44,

        AmbiguousPhoneNumber = 45,

        AdditionalAuthenticationRequired = 46,

        AccountSecurityChanged = 47,


        // =====================================================
        // Session and Token Integration
        // =====================================================

        SessionCreationFailed = 50,

        TokenIssuanceFailed = 51,


        // =====================================================
        // Infrastructure Errors
        // =====================================================

        StorageFailure = 60,

        InternalError = 99
    }
}