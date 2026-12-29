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
    public sealed class MobileOtpRateLimitEntryConfiguration
        : IEntityTypeConfiguration<MobileOtpRateLimitEntry>
    {
        public void Configure(
            EntityTypeBuilder<MobileOtpRateLimitEntry> entity)
        {
            // =====================================================
            // Table and Constraints
            // =====================================================

            entity.ToTable("MobileOtpRateLimitEntries", table =>
            {
                table.HasCheckConstraint(
                    "CK_MobileOtpRateLimitEntries_Kind",
                    "[Kind] IN (1, 2)");

                table.HasCheckConstraint(
                    "CK_MobileOtpRateLimitEntries_Succeeded",
                    "[Kind] = 2 OR [Succeeded] = 0");

                table.HasCheckConstraint(
                    "CK_MobileOtpRateLimitEntries_PhoneHash",
                    "DATALENGTH([PhoneNumberHash]) = 64 AND " +
                    "LEN([PhoneNumberHash]) = 64 AND " +
                    "[PhoneNumberHash] COLLATE Latin1_General_100_BIN2 " +
                    "NOT LIKE '%[^0-9A-F]%'");

                table.HasCheckConstraint(
                    "CK_MobileOtpRateLimitEntries_RequestIp",
                    "LEN(LTRIM(RTRIM([RequestIp]))) > 0");
            });

            // =====================================================
            // Primary Key
            // =====================================================

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            // =====================================================
            // Properties
            // =====================================================

            entity.Property(x => x.Kind)
                .HasColumnType("tinyint")
                .IsRequired();

            entity.Property(x => x.PhoneNumberHash)
                .HasColumnType("varchar(64)")
                .HasMaxLength(64)
                .IsUnicode(false)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();

            entity.Property(x => x.RequestIp)
                .HasColumnType("nvarchar(64)")
                .HasMaxLength(64)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnType("datetime2")
                .IsRequired();

            entity.Property(x => x.Succeeded)
                .HasDefaultValue(false)
                .IsRequired();

            // =====================================================
            // Phone Rate Limiting Index
            // =====================================================

            entity.HasIndex(x => new
            {
                x.Kind,
                x.PhoneNumberHash,
                x.CreatedAtUtc
            })
            .HasDatabaseName(
                "IX_MobileOtpRateLimitEntries_Kind_Phone_Created");

            // =====================================================
            // IP Rate Limiting Index
            // =====================================================

            entity.HasIndex(x => new
            {
                x.Kind,
                x.RequestIp,
                x.CreatedAtUtc
            })
            .HasDatabaseName(
                "IX_MobileOtpRateLimitEntries_Kind_Ip_Created");

            // =====================================================
            // Retention and Cleanup Index
            // =====================================================

            entity.HasIndex(x => x.CreatedAtUtc)
                .HasDatabaseName(
                    "IX_MobileOtpRateLimitEntries_CreatedAtUtc");
        }
    }
}
