using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// درخواست اعتبارسنجی کد تأیید پیامکی.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class OtpVerifyRequestDto
    {
        [Required(ErrorMessage = "شماره موبایل الزامی است.")]
        [StringLength(32)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "شناسه درخواست تأیید الزامی است.")]
        [StringLength(128)]
        public string ChallengeId { get; set; } = string.Empty;

        [Required(ErrorMessage = "کد تأیید الزامی است.")]
        [StringLength(6, MinimumLength = 6)]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "مشخصات دستگاه الزامی است.")]
        public MobileDeviceInfoDto Device { get; set; } = null!;
    }
}
