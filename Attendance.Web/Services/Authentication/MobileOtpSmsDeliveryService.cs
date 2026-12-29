using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.5 - OTP SMS Delivery Service
    ///
    /// Responsibilities:
    /// - Normalized phone number validation
    /// - OTP code validation
    /// - Existing SMS provider integration
    /// - Safe delivery result mapping
    /// - Sensitive data protection
    /// - Cancellation boundary management
    ///
    /// Existing web SMS authentication remains unchanged.
    /// </summary>
    public sealed class MobileOtpSmsDeliveryService
        : IMobileOtpSmsDeliveryService
    {
        // =====================================================
        // Dependencies
        // =====================================================

        private readonly ISmsSender
            _smsSender;

        private readonly IMobilePhoneNormalizer
            _phoneNormalizer;

        private readonly IMobileOtpCryptographicService
            _cryptographicService;

        private readonly ILogger<MobileOtpSmsDeliveryService>
            _logger;


        // =====================================================
        // Constructor
        // =====================================================

        public MobileOtpSmsDeliveryService(
            ISmsSender smsSender,
            IMobilePhoneNormalizer phoneNormalizer,
            IMobileOtpCryptographicService cryptographicService,
            ILogger<MobileOtpSmsDeliveryService> logger)
        {
            ArgumentNullException.ThrowIfNull(smsSender);

            ArgumentNullException.ThrowIfNull(phoneNormalizer);

            ArgumentNullException.ThrowIfNull(
                cryptographicService
            );

            ArgumentNullException.ThrowIfNull(logger);


            _smsSender = smsSender;

            _phoneNormalizer = phoneNormalizer;

            _cryptographicService = cryptographicService;

            _logger = logger;
        }


        // =====================================================
        // 1. Send OTP SMS
        // =====================================================

        public async Task<MobileOtpSmsDeliveryResult>
            SendOtpAsync(
                string normalizedPhoneNumber,
                string otpCode,
                CancellationToken cancellationToken = default)
        {
            // -------------------------------------------------
            // Check Cancellation Before Validation
            // -------------------------------------------------

            if (cancellationToken.IsCancellationRequested)
            {
                return MobileOtpSmsDeliveryResult.Cancelled();
            }


            // -------------------------------------------------
            // Validate Normalized Phone Number
            // -------------------------------------------------

            if (!_phoneNormalizer
                .IsValidNormalizedPhoneNumber(
                    normalizedPhoneNumber))
            {
                _logger.LogWarning(
                    "Mobile OTP SMS request rejected because " +
                    "the normalized phone number was invalid."
                );

                return MobileOtpSmsDeliveryResult.Failed();
            }


            // -------------------------------------------------
            // Validate OTP Code
            //
            // The existing cryptographic service ensures
            // the expected six-digit ASCII format.
            // -------------------------------------------------

            if (!_cryptographicService.IsValidCode(
                otpCode))
            {
                _logger.LogWarning(
                    "Mobile OTP SMS request rejected because " +
                    "the OTP format was invalid."
                );

                return MobileOtpSmsDeliveryResult.Failed();
            }


            // -------------------------------------------------
            // Final Cancellation Boundary
            //
            // ISmsSender does not accept a CancellationToken.
            // Cancellation after provider invocation cannot
            // guarantee that the SMS was not submitted.
            // -------------------------------------------------

            if (cancellationToken.IsCancellationRequested)
            {
                return MobileOtpSmsDeliveryResult.Cancelled();
            }


            // =================================================
            // Invoke Existing SMS Provider
            // =================================================

            try
            {
                // ---------------------------------------------
                // IMPORTANT:
                //
                // Kavenegar VerifyLookup expects the OTP token,
                // not a complete SMS message.
                //
                // Do not prepend or append any text.
                // ---------------------------------------------

                await _smsSender.SendAsync(
                    normalizedPhoneNumber,
                    otpCode
                );


                // ---------------------------------------------
                // Provider operation completed.
                //
                // No handset delivery confirmation is
                // available through the existing interface.
                // ---------------------------------------------

                _logger.LogDebug(
                    "Mobile OTP SMS provider operation " +
                    "completed without an exception."
                );


                return MobileOtpSmsDeliveryResult.Accepted();
            }


            // -------------------------------------------------
            // Provider Cancellation or Timeout
            // -------------------------------------------------

            catch (OperationCanceledException)
            {
                // The provider may already have received
                // the request. Do not retry automatically.

                _logger.LogWarning(
                    "Mobile OTP SMS provider operation " +
                    "was interrupted. Delivery outcome is unknown."
                );


                return MobileOtpSmsDeliveryResult.Unknown();
            }


            // -------------------------------------------------
            // Provider Failure / Unknown Outcome
            //
            // Existing KavenegarSmsSender wraps provider
            // exceptions in a generic Exception.
            //
            // Do not log raw exception messages because they
            // may contain sensitive provider request data.
            // -------------------------------------------------

            catch (Exception)
            {
                _logger.LogWarning(
                    "Mobile OTP SMS provider operation failed " +
                    "or its final outcome could not be established."
                );


                return MobileOtpSmsDeliveryResult.Unknown();
            }
        }
    }
}
