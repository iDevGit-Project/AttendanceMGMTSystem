namespace Attendance.Web.Services.Authentication.Models.Otp
{
    public enum MobileOtpRateLimitKind : byte
    {
        Request = 1,

        Verification = 2
    }

    public enum MobileOtpRateLimitStatus
    {
        Unknown = 0,

        Allowed = 1,

        ResendCooldownActive = 10,

        PhoneLimitExceeded = 11,

        IpLimitExceeded = 12,

        InvalidInput = 20,

        StorageUnavailable = 30
    }

    public sealed class MobileOtpRateLimitResult
    {
        public MobileOtpRateLimitStatus Status { get; }

        public long EntryId { get; }

        public int RetryAfterSeconds { get; }

        public bool IsAllowed =>
            Status == MobileOtpRateLimitStatus.Allowed;

        private MobileOtpRateLimitResult(
            MobileOtpRateLimitStatus status,
            long entryId,
            int retryAfterSeconds)
        {
            Status = status;

            EntryId = entryId;

            RetryAfterSeconds = retryAfterSeconds;
        }

        public static MobileOtpRateLimitResult Allowed(
            long entryId)
        {
            return new MobileOtpRateLimitResult(
                MobileOtpRateLimitStatus.Allowed,
                entryId,
                0);
        }

        public static MobileOtpRateLimitResult Rejected(
            MobileOtpRateLimitStatus status,
            int retryAfterSeconds = 0)
        {
            return new MobileOtpRateLimitResult(
                status,
                0,
                Math.Max(0, retryAfterSeconds));
        }
    }
}