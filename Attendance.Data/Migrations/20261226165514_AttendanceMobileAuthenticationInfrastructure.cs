using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Data.Migrations
{
    /// <inheritdoc />
    public partial class AttendanceMobileAuthenticationInfrastructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppVersion",
                table: "UserSessions",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientType",
                table: "UserSessions",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Web");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                table: "UserSessions",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeviceName",
                table: "UserSessions",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UserRefreshTokens",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserSessionId = table.Column<long>(type: "bigint", nullable: false),
                    TokenHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevocationReason = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ReplacedByTokenId = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRefreshTokens", x => x.Id);
                    table.CheckConstraint("CK_UserRefreshTokens_Expiration", "[ExpiresAtUtc] > [CreatedAtUtc]");
                    table.CheckConstraint("CK_UserRefreshTokens_RevocationDate", "[RevokedAtUtc] IS NULL OR [RevokedAtUtc] >= [CreatedAtUtc]");
                    table.CheckConstraint("CK_UserRefreshTokens_RotationState", "[ReplacedByTokenId] IS NULL OR [RevokedAtUtc] IS NOT NULL");
                    table.CheckConstraint("CK_UserRefreshTokens_SelfReplacement", "[ReplacedByTokenId] IS NULL OR [ReplacedByTokenId] <> [Id]");
                    table.CheckConstraint("CK_UserRefreshTokens_TokenHash", "DATALENGTH([TokenHash]) = 64 AND [TokenHash] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-F]%'");
                    table.ForeignKey(
                        name: "FK_UserRefreshTokens_UserRefreshTokens_ReplacedByTokenId",
                        column: x => x.ReplacedByTokenId,
                        principalTable: "UserRefreshTokens",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRefreshTokens_UserSessions_UserSessionId",
                        column: x => x.UserSessionId,
                        principalTable: "UserSessions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_UserId_ClientType_LogoutAtUtc",
                table: "UserSessions",
                columns: new[] { "UserId", "ClientType", "LogoutAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_UserId_DeviceId",
                table: "UserSessions",
                columns: new[] { "UserId", "DeviceId" },
                filter: "[DeviceId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserSessions_ClientType",
                table: "UserSessions",
                sql: "[ClientType] IN (N'Web', N'Mobile')");

            migrationBuilder.CreateIndex(
                name: "IX_UserRefreshTokens_ExpiresAtUtc",
                table: "UserRefreshTokens",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_UserRefreshTokens_Session_Revoked_Expires",
                table: "UserRefreshTokens",
                columns: new[] { "UserSessionId", "RevokedAtUtc", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_UserRefreshTokens_ReplacedByTokenId",
                table: "UserRefreshTokens",
                column: "ReplacedByTokenId",
                unique: true,
                filter: "[ReplacedByTokenId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_UserRefreshTokens_TokenHash",
                table: "UserRefreshTokens",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserRefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_UserSessions_UserId_ClientType_LogoutAtUtc",
                table: "UserSessions");

            migrationBuilder.DropIndex(
                name: "IX_UserSessions_UserId_DeviceId",
                table: "UserSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserSessions_ClientType",
                table: "UserSessions");

            migrationBuilder.DropColumn(
                name: "AppVersion",
                table: "UserSessions");

            migrationBuilder.DropColumn(
                name: "ClientType",
                table: "UserSessions");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                table: "UserSessions");

            migrationBuilder.DropColumn(
                name: "DeviceName",
                table: "UserSessions");
        }
    }
}
