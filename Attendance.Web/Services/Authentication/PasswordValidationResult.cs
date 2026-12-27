using Attendance.Data.Identity;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// نتیجه داخلی اعتبارسنجی موفق رمز عبور.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.2.2
    /// </summary>
    internal sealed class PasswordValidationResult
    {
        public AppUser User { get; }

        public IReadOnlyList<string> Roles { get; }

        public PasswordValidationResult(
            AppUser user,
            IReadOnlyList<string> roles)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(roles);

            User = user;
            Roles = roles;
        }
    }
}