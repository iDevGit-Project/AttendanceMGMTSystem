using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// مشخصات دستگاه و نسخه اپلیکیشن موبایل.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class MobileDeviceInfoDto
    {
        [Required(ErrorMessage = "شناسه دستگاه الزامی است.")]
        [StringLength(128)]
        public string DeviceId { get; set; } = string.Empty;

        [StringLength(128)]
        public string? DeviceName { get; set; }

        [StringLength(32)]
        public string? AppVersion { get; set; }
    }
}
