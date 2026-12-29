namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.5 - OTP SMS Delivery Result
    ///
    /// Internal SMS operation result.
    /// Must not contain phone numbers, OTP codes,
    /// provider credentials or raw exception messages.
    /// </summary>
    public sealed class MobileOtpSmsDeliveryResult
    {
        // =====================================================
        // Delivery Status
        // =====================================================

        public enum DeliveryStatus
        {
            Unknown = 0,

            Accepted = 1,

            Failed = 2,

            Cancelled = 3
        }


        // =====================================================
        // Constructor
        // =====================================================

        private MobileOtpSmsDeliveryResult(
            DeliveryStatus status)
        {
            Status = status;
        }


        // =====================================================
        // Properties
        // =====================================================

        public DeliveryStatus Status { get; }

        public bool IsAccepted =>
            Status == DeliveryStatus.Accepted;

        public bool IsFailed =>
            Status == DeliveryStatus.Failed;

        public bool IsUnknown =>
            Status == DeliveryStatus.Unknown;

        public bool IsCancelled =>
            Status == DeliveryStatus.Cancelled;


        // =====================================================
        // Accepted
        //
        // Provider operation completed without an exception.
        // This does not confirm delivery to the handset.
        // =====================================================

        public static MobileOtpSmsDeliveryResult Accepted()
        {
            return new MobileOtpSmsDeliveryResult(
                DeliveryStatus.Accepted
            );
        }


        // =====================================================
        // Failed
        //
        // The request was rejected before provider invocation
        // or a definite failure was established.
        // =====================================================

        public static MobileOtpSmsDeliveryResult Failed()
        {
            return new MobileOtpSmsDeliveryResult(
                DeliveryStatus.Failed
            );
        }


        // =====================================================
        // Unknown
        //
        // The final provider-side outcome could not
        // be established reliably.
        // =====================================================

        public static MobileOtpSmsDeliveryResult Unknown()
        {
            return new MobileOtpSmsDeliveryResult(
                DeliveryStatus.Unknown
            );
        }


        // =====================================================
        // Cancelled
        //
        // The request was cancelled before invoking
        // the SMS provider.
        // =====================================================

        public static MobileOtpSmsDeliveryResult Cancelled()
        {
            return new MobileOtpSmsDeliveryResult(
                DeliveryStatus.Cancelled
            );
        }
    }
}
