namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.1 - Mobile Phone Normalization Contract
    ///
    /// استانداردسازی شماره موبایل ایران
    /// قالب استاندارد: 09xxxxxxxxx
    /// </summary>
    public interface IMobilePhoneNormalizer
    {
        // =====================================================
        // Try Normalize Mobile Phone Number
        //
        // در صورت معتبر بودن شماره:
        // true + normalizedPhoneNumber
        //
        // در صورت نامعتبر بودن شماره:
        // false + string.Empty
        // =====================================================

        bool TryNormalize(
            string? phoneNumber,
            out string normalizedPhoneNumber
        );


        // =====================================================
        // Normalize Mobile Phone Number
        //
        // در صورت نامعتبر بودن شماره،
        // ArgumentException ایجاد خواهد شد.
        // =====================================================

        string Normalize(
            string? phoneNumber
        );


        // =====================================================
        // Validate Normalized Mobile Phone Number
        //
        // بررسی شماره موبایل در قالب استاندارد نهایی
        // =====================================================

        bool IsValidNormalizedPhoneNumber(
            string? phoneNumber
        );
    }
}