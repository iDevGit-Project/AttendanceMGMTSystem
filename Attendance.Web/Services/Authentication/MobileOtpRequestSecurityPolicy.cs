using Attendance.Data.Identity;
using Attendance.Web.Services.Authentication.Models.Otp;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.4 - OTP Request Security Policy
    ///
    /// Responsibilities:
    /// - Normalized phone validation
    /// - Identity account lookup
    /// - Phone number uniqueness validation
    /// - Account activity validation
    /// - Identity lockout validation
    /// - Role authorization
    /// - Phone confirmation validation
    /// - Two-factor authentication protection
    ///
    /// This service does not issue authentication tokens.
    /// </summary>
    public sealed class MobileOtpRequestSecurityPolicy
        : IMobileOtpRequestSecurityPolicy
    {
        // =====================================================
        // Constants
        // =====================================================

        private const string DeveloperRole = "Developer";

        private const string AdminRole = "Admin";


        // =====================================================
        // Dependencies
        // =====================================================

        private readonly UserManager<AppUser> _userManager;

        private readonly IMobilePhoneNormalizer _phoneNormalizer;


        // =====================================================
        // Constructor
        // =====================================================

        public MobileOtpRequestSecurityPolicy(
            UserManager<AppUser> userManager,
            IMobilePhoneNormalizer phoneNormalizer)
        {
            ArgumentNullException.ThrowIfNull(userManager);

            ArgumentNullException.ThrowIfNull(phoneNormalizer);

            _userManager = userManager;

            _phoneNormalizer = phoneNormalizer;
        }


        // =====================================================
        // 1. Evaluate OTP Request Security
        // =====================================================

        public async Task<MobileOtpSecurityResult> EvaluateAsync(
            string normalizedPhoneNumber,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();


            // -------------------------------------------------
            // Validate Normalized Phone Number
            // -------------------------------------------------

            if (!_phoneNormalizer
                .IsValidNormalizedPhoneNumber(
                    normalizedPhoneNumber))
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.InvalidPhoneNumber
                );
            }


            // -------------------------------------------------
            // Ensure Required Identity Store Capabilities
            // -------------------------------------------------

            if (!_userManager.SupportsQueryableUsers ||
                !_userManager.SupportsUserPhoneNumber ||
                !_userManager.SupportsUserRole ||
                !_userManager.SupportsUserLockout ||
                !_userManager.SupportsUserTwoFactor)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.InternalError
                );
            }


            // -------------------------------------------------
            // Locate Account by Normalized Phone Number
            //
            // All stored phone formats are normalized before
            // comparison to prevent ambiguous account selection.
            // -------------------------------------------------

            var lookupResult = await FindUserByPhoneAsync(
                normalizedPhoneNumber,
                cancellationToken
            );


            if (lookupResult.Status !=
                MobileOtpChallengeStatus.Success)
            {
                return MobileOtpSecurityResult.Failed(
                    lookupResult.Status
                );
            }


            if (string.IsNullOrWhiteSpace(lookupResult.UserId))
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.InternalError
                );
            }


            // -------------------------------------------------
            // Load Identity Account
            // -------------------------------------------------

            var user = await _userManager.Users

                .AsNoTracking()

                .SingleOrDefaultAsync(
                    x => x.Id == lookupResult.UserId,
                    cancellationToken
                );


            if (user == null)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.UserNotFound
                );
            }


            // -------------------------------------------------
            // Revalidate Current Phone Number
            // -------------------------------------------------

            if (!_phoneNormalizer.TryNormalize(
                    user.PhoneNumber,
                    out var currentPhoneNumber) ||

                !string.Equals(
                    currentPhoneNumber,
                    normalizedPhoneNumber,
                    StringComparison.Ordinal))
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.ChallengeConflict
                );
            }


            // -------------------------------------------------
            // Validate Account Activity
            // -------------------------------------------------

            if (!user.IsActive)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.UserInactive
                );
            }


            // -------------------------------------------------
            // Validate Identity Lockout
            //
            // No Developer or Admin bypass is permitted
            // in the mobile OTP security policy.
            // -------------------------------------------------

            cancellationToken.ThrowIfCancellationRequested();

            if (await _userManager.IsLockedOutAsync(user))
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.UserLockedOut
                );
            }


            // -------------------------------------------------
            // Validate Allowed Roles
            // -------------------------------------------------

            cancellationToken.ThrowIfCancellationRequested();

            var isDeveloper = await _userManager.IsInRoleAsync(
                user,
                DeveloperRole
            );

            cancellationToken.ThrowIfCancellationRequested();

            var isAdmin = await _userManager.IsInRoleAsync(
                user,
                AdminRole
            );


            if (!isDeveloper && !isAdmin)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.UserNotAllowed
                );
            }


            // -------------------------------------------------
            // Validate Confirmed Phone Number
            // -------------------------------------------------

            cancellationToken.ThrowIfCancellationRequested();

            var isPhoneConfirmed =
                await _userManager.IsPhoneNumberConfirmedAsync(
                    user
                );


            if (!isPhoneConfirmed)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.PhoneNumberNotConfirmed
                );
            }


            // -------------------------------------------------
            // Protect Existing Two-Factor Authentication
            //
            // Mobile OTP must not bypass an account's
            // existing two-factor authentication requirements.
            // -------------------------------------------------

            cancellationToken.ThrowIfCancellationRequested();

            var isTwoFactorEnabled =
                await _userManager.GetTwoFactorEnabledAsync(
                    user
                );


            if (isTwoFactorEnabled)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus
                        .AdditionalAuthenticationRequired
                );
            }


            // -------------------------------------------------
            // Security Policy Passed
            //
            // This is eligibility validation only.
            // It does not authenticate the account.
            // -------------------------------------------------

            cancellationToken.ThrowIfCancellationRequested();

            return MobileOtpSecurityResult.Succeeded(
                user.Id
            );
        }


        // =====================================================
        // 2. Find User by Normalized Phone Number
        //
        // Includes inactive and unconfirmed accounts when
        // detecting duplicate phone numbers.
        //
        // Only required columns are loaded.
        // =====================================================

        private async Task<MobileOtpSecurityResult>
            FindUserByPhoneAsync(
                string normalizedPhoneNumber,
                CancellationToken cancellationToken)
        {
            string? matchedUserId = null;


            var candidates = _userManager.Users

                .AsNoTracking()

                .Where(x =>
                    x.PhoneNumber != null &&
                    x.PhoneNumber != string.Empty
                )

                .Select(x => new
                {
                    x.Id,

                    x.PhoneNumber
                })

                .AsAsyncEnumerable();


            await foreach (
                var candidate in candidates
                    .WithCancellation(cancellationToken))
            {
                if (!_phoneNormalizer.TryNormalize(
                    candidate.PhoneNumber,
                    out var candidatePhoneNumber))
                {
                    continue;
                }


                if (!string.Equals(
                    candidatePhoneNumber,
                    normalizedPhoneNumber,
                    StringComparison.Ordinal))
                {
                    continue;
                }


                // ---------------------------------------------
                // More than one account matches the same
                // normalized phone number.
                // ---------------------------------------------

                if (matchedUserId != null)
                {
                    return MobileOtpSecurityResult.Failed(
                        MobileOtpChallengeStatus
                            .AmbiguousPhoneNumber
                    );
                }


                matchedUserId = candidate.Id;
            }


            // -------------------------------------------------
            // No Matching Account
            // -------------------------------------------------

            if (matchedUserId == null)
            {
                return MobileOtpSecurityResult.Failed(
                    MobileOtpChallengeStatus.UserNotFound
                );
            }


            return MobileOtpSecurityResult.Succeeded(
                matchedUserId
            );
        }
    }
}
