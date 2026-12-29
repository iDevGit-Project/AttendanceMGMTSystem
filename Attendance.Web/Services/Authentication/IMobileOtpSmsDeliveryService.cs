using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.5 - OTP SMS Delivery Contract
    ///
    /// Provides a dedicated mobile OTP delivery abstraction
    /// over the existing application SMS provider.
    /// </summary>
    public interface IMobileOtpSmsDeliveryService
    {
        /// <summary>
        /// Sends a generated OTP code to a normalized
        /// Iranian mobile phone number.
        ///
        /// The OTP must never be logged or persisted
        /// in plaintext.
        ///
        /// Cancellation is supported before invoking
        /// the existing SMS provider.
        ///
        /// An accepted result does not guarantee
        /// delivery to the recipient's handset.
        /// </summary>
        Task<MobileOtpSmsDeliveryResult> SendOtpAsync(
            string normalizedPhoneNumber,
            string otpCode,
            CancellationToken cancellationToken = default
        );
    }
}
