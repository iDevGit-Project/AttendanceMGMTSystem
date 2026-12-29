using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.4 - OTP Request Security Policy Contract
    /// </summary>
    public interface IMobileOtpRequestSecurityPolicy
    {
        /// <summary>
        /// Validates whether a normalized phone number belongs
        /// to an account eligible for mobile OTP authentication.
        ///
        /// The returned result is internal and must not be
        /// exposed directly through a public API.
        ///
        /// This method does not create an OTP challenge,
        /// send an SMS or authenticate the user.
        /// </summary>
        Task<MobileOtpSecurityResult> EvaluateAsync(
            string normalizedPhoneNumber,
            CancellationToken cancellationToken = default
        );
    }
}