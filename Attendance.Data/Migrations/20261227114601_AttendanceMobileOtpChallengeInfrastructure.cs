using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Data.Migrations
{
    /// <inheritdoc />
    public partial class AttendanceMobileOtpChallengeInfrastructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MobileOtpChallenges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ChallengeId = table.Column<string>(type: "varchar(43)", unicode: false, maxLength: 43, nullable: false, collation: "Latin1_General_100_BIN2"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PhoneNumberHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    CodeHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    RequestIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MobileOtpChallenges", x => x.Id);
                    table.CheckConstraint("CK_MobileOtpChallenges_Attempts", "[MaxAttempts] > 0 AND [FailedAttempts] >= 0 AND [FailedAttempts] <= [MaxAttempts]");
                    table.CheckConstraint("CK_MobileOtpChallenges_ChallengeId", "DATALENGTH([ChallengeId]) = 43 AND LEN([ChallengeId]) = 43 AND [ChallengeId] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Za-z0-9_-]%'");
                    table.CheckConstraint("CK_MobileOtpChallenges_CodeHash", "DATALENGTH([CodeHash]) = 64 AND LEN([CodeHash]) = 64 AND [CodeHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                    table.CheckConstraint("CK_MobileOtpChallenges_ConsumedAt", "[ConsumedAtUtc] IS NULL OR ([ConsumedAtUtc] >= [CreatedAtUtc] AND [ConsumedAtUtc] < [ExpiresAtUtc] AND [FailedAttempts] < [MaxAttempts])");
                    table.CheckConstraint("CK_MobileOtpChallenges_DeviceId", "LEN(LTRIM(RTRIM([DeviceId]))) > 0");
                    table.CheckConstraint("CK_MobileOtpChallenges_Expiration", "[ExpiresAtUtc] > [CreatedAtUtc]");
                    table.CheckConstraint("CK_MobileOtpChallenges_PhoneNumberHash", "DATALENGTH([PhoneNumberHash]) = 64 AND LEN([PhoneNumberHash]) = 64 AND [PhoneNumberHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                    table.CheckConstraint("CK_MobileOtpChallenges_RequestIp", "LEN(LTRIM(RTRIM([RequestIp]))) > 0");
                    table.CheckConstraint("CK_MobileOtpChallenges_RevokedAt", "[RevokedAtUtc] IS NULL OR [RevokedAtUtc] >= [CreatedAtUtc]");
                    table.CheckConstraint("CK_MobileOtpChallenges_TerminalState", "[ConsumedAtUtc] IS NULL OR [RevokedAtUtc] IS NULL");
                    table.ForeignKey(
                        name: "FK_MobileOtpChallenges_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MobileOtpChallenges_ExpiresAtUtc",
                table: "MobileOtpChallenges",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_MobileOtpChallenges_Phone_Device_CreatedAtUtc",
                table: "MobileOtpChallenges",
                columns: new[] { "PhoneNumberHash", "DeviceId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MobileOtpChallenges_PhoneNumberHash_CreatedAtUtc",
                table: "MobileOtpChallenges",
                columns: new[] { "PhoneNumberHash", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MobileOtpChallenges_RequestIp_CreatedAtUtc",
                table: "MobileOtpChallenges",
                columns: new[] { "RequestIp", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MobileOtpChallenges_UserId_CreatedAtUtc",
                table: "MobileOtpChallenges",
                columns: new[] { "UserId", "CreatedAtUtc" },
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MobileOtpChallenges_ChallengeId",
                table: "MobileOtpChallenges",
                column: "ChallengeId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MobileOtpChallenges");
        }
    }
}
