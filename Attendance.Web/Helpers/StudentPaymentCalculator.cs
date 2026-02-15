using Attendance.Data.Entities;

namespace Attendance.Web.Helpers
{
    public static class StudentPaymentCalculator
    {
        public static PaymentStatus GetStatus(decimal approved, decimal paidSum)
        {
            if (approved <= 0m) return PaymentStatus.Unpaid;
            if (paidSum <= 0m) return PaymentStatus.Unpaid;
            if (paidSum >= approved) return PaymentStatus.Paid;
            return PaymentStatus.InProgress;
        }

        public static decimal GetClampedPaid(decimal approved, decimal paidSum)
        {
            if (approved <= 0m) return 0m;
            if (paidSum < 0m) return 0m;
            return paidSum > approved ? approved : paidSum;
        }
    }
}
