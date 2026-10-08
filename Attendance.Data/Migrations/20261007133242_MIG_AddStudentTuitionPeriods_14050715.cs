using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Data.Migrations
{
    /// <inheritdoc />
    public partial class MIG_AddStudentTuitionPeriods_14050715 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StudentTuitionPeriodId",
                table: "StudentPayments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StudentTuitionPeriods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    PersianYear = table.Column<int>(type: "int", nullable: false),
                    HalfYear = table.Column<byte>(type: "tinyint", nullable: false),
                    ApprovedAmount = table.Column<decimal>(type: "decimal(18,0)", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentTuitionPeriods", x => x.Id);
                    table.CheckConstraint("CK_StudentTuitionPeriods_ApprovedAmount", "[ApprovedAmount] >= 0");
                    table.CheckConstraint("CK_StudentTuitionPeriods_HalfYear", "[HalfYear] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_StudentTuitionPeriods_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentPayments_StudentId_StudentTuitionPeriodId",
                table: "StudentPayments",
                columns: new[] { "StudentId", "StudentTuitionPeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentPayments_StudentTuitionPeriodId",
                table: "StudentPayments",
                column: "StudentTuitionPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTuitionPeriods_PersianYear_HalfYear",
                table: "StudentTuitionPeriods",
                columns: new[] { "PersianYear", "HalfYear" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentTuitionPeriods_StudentId_PersianYear_HalfYear",
                table: "StudentTuitionPeriods",
                columns: new[] { "StudentId", "PersianYear", "HalfYear" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentPayments_StudentTuitionPeriods_StudentTuitionPeriodId",
                table: "StudentPayments",
                column: "StudentTuitionPeriodId",
                principalTable: "StudentTuitionPeriods",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StudentPayments_StudentTuitionPeriods_StudentTuitionPeriodId",
                table: "StudentPayments");

            migrationBuilder.DropTable(
                name: "StudentTuitionPeriods");

            migrationBuilder.DropIndex(
                name: "IX_StudentPayments_StudentId_StudentTuitionPeriodId",
                table: "StudentPayments");

            migrationBuilder.DropIndex(
                name: "IX_StudentPayments_StudentTuitionPeriodId",
                table: "StudentPayments");

            migrationBuilder.DropColumn(
                name: "StudentTuitionPeriodId",
                table: "StudentPayments");
        }
    }
}
