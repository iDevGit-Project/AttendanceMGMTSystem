using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// درخواست ارسال کد تأیید پیامکی.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class OtpRequestDto
    {
        [Required(ErrorMessage = "شماره موبایل الزامی است.")]
        [StringLength(32)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "مشخصات دستگاه الزامی است.")]
        public MobileDeviceInfoDto Device { get; set; } = null!;
    }
}