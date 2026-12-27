using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// درخواست تمدید توکن احراز هویت موبایل.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class RefreshTokenRequestDto
    {
        [Required(ErrorMessage = "توکن تمدید الزامی است.")]
        [StringLength(43, MinimumLength = 43)]
        [RegularExpression(@"^[A-Za-z0-9_-]{43}$")]
        public string RefreshToken { get; set; } = string.Empty;

        [Required(ErrorMessage = "شناسه دستگاه الزامی است.")]
        [StringLength(128)]
        public string DeviceId { get; set; } = string.Empty;
    }
}
