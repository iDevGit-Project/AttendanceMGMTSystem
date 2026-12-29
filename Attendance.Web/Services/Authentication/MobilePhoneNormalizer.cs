using System.Text;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.1 - Mobile Phone Normalization Service
    ///
    /// Iranian Mobile Phone Normalization
    /// Persian / Arabic / English Digits
    /// Strict Input Validation
    /// </summary>
    public sealed class MobilePhoneNormalizer
        : IMobilePhoneNormalizer
    {
        // =====================================================
        // Constants
        // =====================================================

        private const int NormalizedPhoneLength = 11;

        private const int MaxInputLength = 64;

        private const string LocalMobilePrefix = "09";

        private const string InternationalPrefix = "+98";

        private const string CountryCodePrefix = "98";

        private const string InternationalDialingPrefix = "0098";


        // =====================================================
        // 1. Try Normalize Mobile Phone Number
        // =====================================================

        public bool TryNormalize(
            string? phoneNumber,
            out string normalizedPhoneNumber)
        {
            normalizedPhoneNumber = string.Empty;


            // -------------------------------------------------
            // Validate Initial Input
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                return false;
            }

            if (phoneNumber.Length > MaxInputLength)
            {
                return false;
            }


            // -------------------------------------------------
            // Normalize Characters
            // -------------------------------------------------

            var builder = new StringBuilder(
                phoneNumber.Length
            );

            foreach (var character in phoneNumber.Trim())
            {
                var normalizedCharacter =
                    NormalizeDigit(character);


                // ---------------------------------------------
                // Accept ASCII Digits
                // ---------------------------------------------

                if (normalizedCharacter >= '0' &&
                    normalizedCharacter <= '9')
                {
                    builder.Append(
                        normalizedCharacter
                    );

                    continue;
                }


                // ---------------------------------------------
                // Accept International Prefix Symbol
                //
                // علامت + فقط در ابتدای شماره مجاز است.
                // ---------------------------------------------

                if (normalizedCharacter == '+')
                {
                    if (builder.Length != 0)
                    {
                        return false;
                    }

                    builder.Append('+');

                    continue;
                }


                // ---------------------------------------------
                // Ignore Allowed Formatting Characters
                // ---------------------------------------------

                if (IsAllowedFormattingCharacter(
                    normalizedCharacter))
                {
                    continue;
                }


                // ---------------------------------------------
                // Reject Unsupported Characters
                //
                // حروف و کاراکترهای غیرمجاز حذف نمی‌شوند؛
                // بلکه کل شماره نامعتبر شناخته می‌شود.
                // ---------------------------------------------

                return false;
            }


            // -------------------------------------------------
            // Validate Intermediate Result
            // -------------------------------------------------

            if (builder.Length == 0)
            {
                return false;
            }

            var candidate = builder.ToString();


            // -------------------------------------------------
            // Convert International Format: +98
            //
            // +989123456789
            //          ↓
            // 09123456789
            // -------------------------------------------------

            if (candidate.StartsWith(
                InternationalPrefix,
                StringComparison.Ordinal))
            {
                candidate =
                    "0" +
                    candidate.Substring(
                        InternationalPrefix.Length
                    );
            }


            // -------------------------------------------------
            // Convert International Format: 0098
            // -------------------------------------------------

            else if (candidate.StartsWith(
                InternationalDialingPrefix,
                StringComparison.Ordinal))
            {
                candidate =
                    "0" +
                    candidate.Substring(
                        InternationalDialingPrefix.Length
                    );
            }


            // -------------------------------------------------
            // Convert Country Code Format: 98
            // -------------------------------------------------

            else if (candidate.StartsWith(
                CountryCodePrefix,
                StringComparison.Ordinal))
            {
                candidate =
                    "0" +
                    candidate.Substring(
                        CountryCodePrefix.Length
                    );
            }


            // -------------------------------------------------
            // Convert Mobile Number Without Leading Zero
            //
            // 9123456789
            //       ↓
            // 09123456789
            // -------------------------------------------------

            else if (
                candidate.Length == 10 &&
                candidate[0] == '9')
            {
                candidate = "0" + candidate;
            }


            // -------------------------------------------------
            // Final Validation
            // -------------------------------------------------

            if (!IsValidNormalizedPhoneNumber(candidate))
            {
                return false;
            }


            // -------------------------------------------------
            // Return Normalized Phone Number
            // -------------------------------------------------

            normalizedPhoneNumber = candidate;

            return true;
        }


        // =====================================================
        // 2. Normalize Mobile Phone Number
        // =====================================================

        public string Normalize(
            string? phoneNumber)
        {
            if (!TryNormalize(
                phoneNumber,
                out var normalizedPhoneNumber))
            {
                throw new ArgumentException(
                    "The Iranian mobile phone number is invalid.",
                    nameof(phoneNumber)
                );
            }

            return normalizedPhoneNumber;
        }


        // =====================================================
        // 3. Validate Normalized Mobile Phone Number
        //
        // Exactly 11 ASCII Digits
        // Must Start With 09
        // =====================================================

        public bool IsValidNormalizedPhoneNumber(
            string? phoneNumber)
        {
            if (string.IsNullOrEmpty(phoneNumber))
            {
                return false;
            }

            if (phoneNumber.Length !=
                NormalizedPhoneLength)
            {
                return false;
            }

            if (!phoneNumber.StartsWith(
                LocalMobilePrefix,
                StringComparison.Ordinal))
            {
                return false;
            }


            // -------------------------------------------------
            // Validate ASCII Digits
            // -------------------------------------------------

            foreach (var character in phoneNumber)
            {
                if (character < '0' ||
                    character > '9')
                {
                    return false;
                }
            }

            return true;
        }


        // =====================================================
        // 4. Normalize Persian and Arabic Digits
        // =====================================================

        private static char NormalizeDigit(
            char character)
        {
            // -------------------------------------------------
            // Persian Digits
            // Unicode: U+06F0 - U+06F9
            // -------------------------------------------------

            if (character >= '\u06F0' &&
                character <= '\u06F9')
            {
                return (char)(
                    '0' +
                    character -
                    '\u06F0'
                );
            }


            // -------------------------------------------------
            // Arabic Digits
            // Unicode: U+0660 - U+0669
            // -------------------------------------------------

            if (character >= '\u0660' &&
                character <= '\u0669')
            {
                return (char)(
                    '0' +
                    character -
                    '\u0660'
                );
            }


            // -------------------------------------------------
            // Return Original Character
            // -------------------------------------------------

            return character;
        }


        // =====================================================
        // 5. Allowed Formatting Characters
        //
        // فقط جداکننده‌های مشخص و مجاز پذیرفته می‌شوند.
        // =====================================================

        private static bool IsAllowedFormattingCharacter(
            char character)
        {
            return character == ' ' ||

                   // Standard Hyphen
                   character == '-' ||

                   // Non-Breaking Space
                   character == '\u00A0' ||

                   // Narrow Non-Breaking Space
                   character == '\u202F';
        }
    }
}
