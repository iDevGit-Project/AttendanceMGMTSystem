namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.2 - OTP Challenge Status
    ///
    /// وضعیت داخلی عملیات مدیریت درخواست OTP
    ///
    /// مقادیر این Enum نباید مستقیماً
    /// به کاربران API نمایش داده شوند.
    /// </summary>
    public enum MobileOtpChallengeStatus
    {
        // =====================================================
        // Default State
        // =====================================================

        Unknown = 0,


        // =====================================================
        // Successful Challenge Processing
        // =====================================================

        Success = 1,


        // =====================================================
        // Input Validation
        // =====================================================

        InvalidPhoneNumber = 10,

        InvalidDeviceId = 11,

        InvalidRequestIp = 12,


        // =====================================================
        // User Security Validation
        // =====================================================

        UserNotFound = 20,

        UserInactive = 21,

        UserLockedOut = 22,

        UserNotAllowed = 23,

        PhoneNumberNotConfirmed = 24,

        AmbiguousPhoneNumber = 25,

        AdditionalAuthenticationRequired = 26,


        // =====================================================
        // Rate Limiting
        // =====================================================

        ResendCooldownActive = 30,

        PhoneRequestLimitExceeded = 31,

        IpRequestLimitExceeded = 32,

        PhoneVerificationLimitExceeded = 33,

        IpVerificationLimitExceeded = 34,


        // =====================================================
        // Challenge Lifecycle
        // =====================================================

        ChallengeNotFound = 40,

        ChallengeExpired = 41,

        ChallengeConsumed = 42,

        ChallengeRevoked = 43,

        ChallengeAttemptsExceeded = 44,

        ChallengeConflict = 45,


        // =====================================================
        // Infrastructure Errors
        // =====================================================

        SmsDeliveryFailed = 50,

        StorageFailure = 51,

        InternalError = 99
    }
}