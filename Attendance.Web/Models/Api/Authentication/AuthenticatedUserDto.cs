namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// اطلاعات مجاز کاربر احرازشده.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class AuthenticatedUserDto
    {
        public string Id { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string? FullName { get; set; }

        public IReadOnlyList<string> Roles { get; set; }
            = Array.Empty<string>();
    }
}