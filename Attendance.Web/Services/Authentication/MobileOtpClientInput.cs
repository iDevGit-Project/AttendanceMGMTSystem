using System.Net;
using System.Net.Sockets;

namespace Attendance.Web.Services.Authentication
{
    internal static class MobileOtpClientInput
    {
        // =====================================================
        // Device Identifier Validation
        // =====================================================

        public static bool IsValidDeviceId(string? deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId) ||
                deviceId.Length > 128)
            {
                return false;
            }

            foreach (var character in deviceId)
            {
                if (character < 0x21 || character > 0x7E)
                {
                    return false;
                }
            }

            return true;
        }

        // =====================================================
        // Optional Device Metadata
        // =====================================================

        public static bool IsValidMetadata(
            string? value,
            int maxLength)
        {
            if (value is null)
            {
                return true;
            }

            if (value.Length > maxLength)
            {
                return false;
            }

            foreach (var character in value)
            {
                if (char.IsControl(character))
                {
                    return false;
                }
            }

            return true;
        }

        // =====================================================
        // IP Address Normalization
        // =====================================================

        public static bool TryNormalizeIp(
            string? value,
            out string normalizedIp)
        {
            normalizedIp = string.Empty;

            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            if (!IPAddress.TryParse(value, out var address))
            {
                return false;
            }

            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                address = new IPAddress(
                    address.GetAddressBytes());
            }

            if (address.Equals(IPAddress.Any) ||
                address.Equals(IPAddress.IPv6Any))
            {
                return false;
            }

            normalizedIp = address.ToString();

            return normalizedIp.Length <= 64;
        }
    }
}