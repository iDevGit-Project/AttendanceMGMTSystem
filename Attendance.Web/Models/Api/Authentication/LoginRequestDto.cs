using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// درخواست ورود به اپلیکیشن موبایل با رمز عبور.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class LoginRequestDto
    {
        [Required(ErrorMessage = "نام کاربری الزامی است.")]
        [StringLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "رمز عبور الزامی است.")]
        [StringLength(1024)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "مشخصات دستگاه الزامی است.")]
        public MobileDeviceInfoDto Device { get; set; } = null!;
    }
}
