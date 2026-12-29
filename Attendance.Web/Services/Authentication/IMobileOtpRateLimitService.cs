using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    public interface IMobileOtpRateLimitService
    {
        // =====================================================
        // Reserve Request or Verification Attempt
        // =====================================================

        Task<MobileOtpRateLimitResult> ReserveAsync(
            MobileOtpRateLimitKind kind,
            string normalizedPhoneNumber,
            string requestIp,
            CancellationToken cancellationToken = default);

        // =====================================================
        // Mark Successfully Committed Verification
        // =====================================================

        Task MarkVerificationSucceededAsync(
            long entryId,
            CancellationToken cancellationToken = default);
    }
}