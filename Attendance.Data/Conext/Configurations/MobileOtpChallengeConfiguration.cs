using Attendance.Data.Identity;
using Attendance.Data.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Conext.Configurations
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.4 - OTP Challenge DbContext &amp; Fluent API Configuration
    ///
    /// SQL Server / EF Core 8
    /// </summary>
    public sealed class MobileOtpChallengeConfiguration
        : IEntityTypeConfiguration<MobileOtpChallenge>
    {
        // =========================================================
        // Binary Collation
        // Case-Sensitive Comparison for Base64Url and Hash Values
        // =========================================================

        private const string BinaryCollation =
            "Latin1_General_100_BIN2";


        public void Configure(
            EntityTypeBuilder<MobileOtpChallenge> entity)
        {
            // =====================================================
            // Table and Database Check Constraints
            // =====================================================

            entity.ToTable("MobileOtpChallenges", tableBuilder =>
            {
                // =================================================
                // ChallengeId
                // Base64Url / 32 Random Bytes / 43 Characters
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_ChallengeId",

                    "DATALENGTH([ChallengeId]) = 43 AND " +
                    "LEN([ChallengeId]) = 43 AND " +
                    "[ChallengeId] COLLATE Latin1_General_100_BIN2 " +
                    "NOT LIKE '%[^A-Za-z0-9_-]%'"
                );


                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_Activation",
                    "[ActivatedAtUtc] IS NULL OR " +
                    "([ActivatedAtUtc] >= [CreatedAtUtc] AND " +
                    "[ActivatedAtUtc] < [ExpiresAtUtc])");

                // =================================================
                // PhoneNumberHash
                // HMAC-SHA256 / Uppercase Hexadecimal
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_PhoneNumberHash",

                    "DATALENGTH([PhoneNumberHash]) = 64 AND " +
                    "LEN([PhoneNumberHash]) = 64 AND " +
                    "[PhoneNumberHash] COLLATE Latin1_General_100_BIN2 " +
                    "NOT LIKE '%[^0-9A-F]%'"
                );


                // =================================================
                // CodeHash
                // HMAC-SHA256 / Uppercase Hexadecimal
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_CodeHash",

                    "DATALENGTH([CodeHash]) = 64 AND " +
                    "LEN([CodeHash]) = 64 AND " +
                    "[CodeHash] COLLATE Latin1_General_100_BIN2 " +
                    "NOT LIKE '%[^0-9A-F]%'"
                );


                // =================================================
                // Challenge Expiration
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_Expiration",

                    "[ExpiresAtUtc] > [CreatedAtUtc]"
                );


                // =================================================
                // Verification Attempt Management
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_Attempts",

                    "[MaxAttempts] > 0 AND " +
                    "[FailedAttempts] >= 0 AND " +
                    "[FailedAttempts] <= [MaxAttempts]"
                );


                // =================================================
                // Challenge Consumption
                //
                // مصرف موفق باید بعد از ایجاد و قبل از انقضا باشد.
                // تعداد تلاش‌های ناموفق نیز نباید به سقف رسیده باشد.
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_ConsumedAt",

                    "[ConsumedAtUtc] IS NULL OR " +
                    "([ConsumedAtUtc] >= [CreatedAtUtc] AND " +
                    "[ConsumedAtUtc] < [ExpiresAtUtc] AND " +
                    "[FailedAttempts] < [MaxAttempts])"
                );


                // =================================================
                // Challenge Revocation
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_RevokedAt",

                    "[RevokedAtUtc] IS NULL OR " +
                    "[RevokedAtUtc] >= [CreatedAtUtc]"
                );


                // =================================================
                // Terminal State
                //
                // یک Challenge نمی‌تواند هم مصرف شده
                // و هم ابطال شده باشد.
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_TerminalState",

                    "[ConsumedAtUtc] IS NULL OR " +
                    "[RevokedAtUtc] IS NULL"
                );


                // =================================================
                // Device Identifier
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_DeviceId",

                    "LEN(LTRIM(RTRIM([DeviceId]))) > 0"
                );


                // =================================================
                // Request IP Address
                // =================================================

                tableBuilder.HasCheckConstraint(
                    "CK_MobileOtpChallenges_RequestIp",

                    "LEN(LTRIM(RTRIM([RequestIp]))) > 0"
                );
            });


            // =====================================================
            // Primary Key
            // =====================================================

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .UseIdentityColumn();


            // =====================================================
            // Challenge Identity
            // =====================================================

            entity.Property(x => x.ChallengeId)
                .HasColumnType("varchar(43)")
                .HasMaxLength(43)
                .IsUnicode(false)
                .UseCollation(BinaryCollation)
                .IsRequired();


            // =====================================================
            // User Identification
            // =====================================================

            entity.Property(x => x.UserId)
                .HasColumnType("nvarchar(450)")
                .HasMaxLength(450)
                .IsRequired(false);


            // =====================================================
            // Phone Number Hash
            // =====================================================

            entity.Property(x => x.PhoneNumberHash)
                .HasColumnType("varchar(64)")
                .HasMaxLength(64)
                .IsUnicode(false)
                .UseCollation(BinaryCollation)
                .IsRequired();


            // =====================================================
            // Device Information
            // =====================================================

            entity.Property(x => x.DeviceId)
                .HasColumnType("nvarchar(128)")
                .HasMaxLength(128)
                .UseCollation(BinaryCollation)
                .IsRequired();


            // =====================================================
            // OTP Code Hash
            // =====================================================

            entity.Property(x => x.CodeHash)
                .HasColumnType("varchar(64)")
                .HasMaxLength(64)
                .IsUnicode(false)
                .UseCollation(BinaryCollation)
                .IsRequired();


            // =====================================================
            // DateTime Information - UTC
            // =====================================================

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnType("datetime2")
                .IsRequired();

            entity.Property(x => x.ExpiresAtUtc)
                .HasColumnType("datetime2")
                .IsRequired();

            entity.Property(x => x.ConsumedAtUtc)
                .HasColumnType("datetime2")
                .IsRequired(false);

            entity.Property(x => x.RevokedAtUtc)
                .HasColumnType("datetime2")
                .IsRequired(false);

            // =====================================================
            // API-04.3.9 - Challenge Activation
            // =====================================================

            entity.Property(x => x.ActivatedAtUtc)
                .HasColumnType("datetime2")
                .IsRequired(false);


            // =====================================================
            // Verification Attempt Management
            // =====================================================

            entity.Property(x => x.FailedAttempts)
                .HasColumnType("int")
                .IsRequired()
                .HasDefaultValue(0);


            // مقدار MaxAttempts هنگام ایجاد Challenge
            // از MobileOtpSettings دریافت خواهد شد.

            entity.Property(x => x.MaxAttempts)
                .HasColumnType("int")
                .IsRequired();


            // =====================================================
            // Network Information
            // =====================================================

            entity.Property(x => x.RequestIp)
                .HasColumnType("nvarchar(64)")
                .HasMaxLength(64)
                .IsRequired();


            // =====================================================
            // Optimistic Concurrency
            // =====================================================

            entity.Property(x => x.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken()
                .IsRequired();


            // =====================================================
            // Relationship: MobileOtpChallenge -> AppUser
            //
            // Optional Foreign Key
            //
            // در صورت حذف کاربر، سابقه Challenge حذف نمی‌شود
            // و مقدار UserId به NULL تغییر خواهد کرد.
            // =====================================================

            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName(
                    "FK_MobileOtpChallenges_AspNetUsers_UserId"
                );


            // =====================================================
            // Unique ChallengeId Index
            // =====================================================

            entity.HasIndex(x => x.ChallengeId)
                .IsUnique()
                .HasDatabaseName(
                    "UX_MobileOtpChallenges_ChallengeId"
                );


            // =====================================================
            // Phone Number Request Lookup Index
            //
            // برای بررسی درخواست‌های شماره موبایل
            // در بازه زمانی مشخص
            // =====================================================

            entity.HasIndex(x => new
            {
                x.PhoneNumberHash,
                x.CreatedAtUtc
            })
            .HasDatabaseName(
                "IX_MobileOtpChallenges_PhoneNumberHash_CreatedAtUtc"
            );


            // =====================================================
            // IP Address Request Lookup Index
            //
            // برای بررسی درخواست‌های ثبت‌شده از یک IP
            // =====================================================

            entity.HasIndex(x => new
            {
                x.RequestIp,
                x.CreatedAtUtc
            })
            .HasDatabaseName(
                "IX_MobileOtpChallenges_RequestIp_CreatedAtUtc"
            );


            // =====================================================
            // User Request Lookup Index
            // =====================================================

            entity.HasIndex(x => new
            {
                x.UserId,
                x.CreatedAtUtc
            })
            .HasFilter("[UserId] IS NOT NULL")
            .HasDatabaseName(
                "IX_MobileOtpChallenges_UserId_CreatedAtUtc"
            );


            // =====================================================
            // Phone and Device Request Lookup Index
            // =====================================================

            entity.HasIndex(x => new
            {
                x.PhoneNumberHash,
                x.DeviceId,
                x.CreatedAtUtc
            })
            .HasDatabaseName(
                "IX_MobileOtpChallenges_Phone_Device_CreatedAtUtc"
            );


            // =====================================================
            // Expiration and Cleanup Index
            //
            // برای شناسایی و پاکسازی Challengeهای منقضی‌شده
            // =====================================================

            entity.HasIndex(x => x.ExpiresAtUtc)
                .HasDatabaseName(
                    "IX_MobileOtpChallenges_ExpiresAtUtc"
                );
        }
    }
}
