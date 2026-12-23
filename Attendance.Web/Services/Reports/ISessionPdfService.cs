using Attendance.Data.Entities;

namespace Attendance.Web.Services.Reports
{
    public interface ISessionPdfService
    {
        /// <summary>
        /// Generates an attendance session report as a PDF byte array.
        /// </summary>
        /// <param name="session">
        /// Attendance session including its records and students.
        /// </param>
        /// <returns>
        /// Generated PDF file content.
        /// </returns>
        byte[] GeneratePdf(AttendanceSession session);

        /// <summary>
        /// Generates a safe PDF file name using the session title.
        /// </summary>
        string GetFileName(AttendanceSession session);
    }
}
