using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// درخواست خروج از نشست اپلیکیشن موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.1 - Authentication Contracts
    /// </summary>
    public sealed class LogoutRequestDto
    {
        /// <summary>
        /// شناسه دستگاه درخواست‌کننده خروج.
        /// </summary>
        [Required(ErrorMessage = "شناسه دستگاه الزامی است.")]
        [StringLength(128)]
        public string DeviceId { get; set; } = string.Empty;
    }
}
