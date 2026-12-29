using Attendance.Data.Conext;
using Attendance.Web.Models.Api.Authentication;
using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - OTP Verification Service Contract
    ///
    /// Internal transactional authentication service.
    /// </summary>
    public interface IMobileOtpVerificationService
    {
        /// <summary>
        /// Verifies and consumes an OTP challenge.
        ///
        /// The trusted server-side authentication callback
        /// must use the supplied ApplicationDbContext
        /// and the existing database transaction.
        ///
        /// The callback must not commit or replace
        /// the transaction.
        ///
        /// Public endpoint integration requires
        /// aggregate rate limiting and full orchestration.
        /// </summary>
        Task<MobileOtpVerificationResult> VerifyAsync(
            MobileOtpVerificationRequest request,

            Func<
                ApplicationDbContext,
                MobileOtpVerifiedContext,
                CancellationToken,
                Task<AuthenticationResponseDto>
            > issueAuthenticationAsync,

            CancellationToken cancellationToken = default
        );
    }
}