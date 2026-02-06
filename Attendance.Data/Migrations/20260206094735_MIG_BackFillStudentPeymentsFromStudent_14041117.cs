using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Data.Migrations
{
    /// <inheritdoc />
    public partial class MIG_BackFillStudentPeymentsFromStudent_14041117 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) فقط برای کسانی که PaidAmountSoFar > 0 دارند، یک رکورد پرداخت اولیه ثبت می‌کنیم
            // 2) PaidAt را فعلاً زمان اجرای Migration می‌گذاریم (UTC)
            // 3) Note را مشخص می‌گذاریم تا قابل تشخیص باشد (برای Down یا بررسی)

            migrationBuilder.Sql(@"
                    INSERT INTO StudentPayments (StudentId, Amount, PaidAt, Note)
                    SELECT
                        s.Id,
                        s.PaidAmountSoFar,
                        GETUTCDATE(),
                        N'انتقال از سیستم قبلی (PaidAmountSoFar)'
                    FROM Students s
                    WHERE s.PaidAmountSoFar IS NOT NULL
                      AND s.PaidAmountSoFar > 0
                      AND NOT EXISTS (
                          SELECT 1 FROM StudentPayments p
                          WHERE p.StudentId = s.Id
                            AND p.Note = N'انتقال از سیستم قبلی (PaidAmountSoFar)'
                      );
                    ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // فقط رکوردهایی که با Note مشخص درج شده‌اند حذف می‌شوند
            migrationBuilder.Sql(@"
            DELETE FROM StudentPayments
            WHERE Note = N'انتقال از سیستم قبلی (PaidAmountSoFar)';
            ");
        }
    }
}

