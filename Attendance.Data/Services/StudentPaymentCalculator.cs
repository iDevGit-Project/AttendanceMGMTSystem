using Attendance.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Services
{
    public static class StudentPaymentCalculator
    {
        public static (decimal paidCapped, PaymentStatus status) Compute(decimal? approved, decimal totalPaidRaw)
        {
            var approvedVal = approved ?? 0;

            if (approvedVal <= 0)
                return (0, PaymentStatus.Unpaid);

            var paidCapped = Math.Min(totalPaidRaw, approvedVal);

            if (paidCapped <= 0)
                return (0, PaymentStatus.Unpaid);

            if (paidCapped >= approvedVal)
                return (approvedVal, PaymentStatus.Paid);

            return (paidCapped, PaymentStatus.InProgress);
        }
    }
}
