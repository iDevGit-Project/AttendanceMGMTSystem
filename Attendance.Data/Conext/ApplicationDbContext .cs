using Attendance.Data.Entities;
using Attendance.Data.Entities.Attendance.Data.Entities;
using Attendance.Data.Identity;
using Attendance.Data.Security;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Attendance.Data.Conext
{
    public class ApplicationDbContext : IdentityDbContext<AppUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        public DbSet<Student> Students { get; set; } = null!;
        public DbSet<Teacher> Teachers { get; set; } = null!;
        public DbSet<Class> Classes { get; set; } = null!;
        public DbSet<StudentPayment> StudentPayments { get; set; } = null!;
        public DbSet<AttendanceSession> AttendanceSessions { get; set; } = null!;
        public DbSet<AttendanceRecord> AttendanceRecords { get; set; } = null!;

        // Security
        public DbSet<UserSession> UserSessions { get; set; } = null!;
        public DbSet<LoginAttempt> LoginAttempts { get; set; } = null!;
        public DbSet<AuditEvent> AuditEvents { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // =========================================================
            // Student - Indexes
            // =========================================================
            modelBuilder.Entity<Student>()
                .HasIndex(x => x.NationalCode)
                .IsUnique()
                .HasFilter("[NationalCode] IS NOT NULL AND [IsActive] = 1");

            modelBuilder.Entity<Student>().HasIndex(x => x.LastName);

            // =========================================================
            // Student - Mapping
            // =========================================================
            modelBuilder.Entity<Student>(entity =>
            {
                entity.Property(e => e.BirthDate).HasColumnType("datetime2");
                entity.Property(e => e.EntryDate).HasColumnType("datetime2");

                // enum -> tinyint
                entity.Property(e => e.PaymentStatus)
                      .HasConversion<byte>()
                      .HasColumnType("tinyint")
                      .HasDefaultValue(PaymentStatus.Unpaid);

                entity.Property(e => e.ApprovedSixMonthTuition)
                      .HasColumnType("decimal(18,0)");

                entity.Property(e => e.PaidAmountSoFar)
                      .HasColumnType("decimal(18,0)");

                entity.Property(e => e.WorkgroupName)
                      .HasMaxLength(200);
            });

            // Student RowVersion
            modelBuilder.Entity<Student>()
                .Property(s => s.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();

            // =========================================================
            // StudentPayment
            // =========================================================
            modelBuilder.Entity<StudentPayment>(entity =>
            {
                entity.ToTable("StudentPayments");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Amount)
                      .HasColumnType("decimal(18,0)")
                      .IsRequired();

                entity.Property(x => x.PaidAt).IsRequired();
                entity.Property(x => x.Note).HasMaxLength(500);

                entity.HasOne(x => x.Student)
                      .WithMany(s => s.Payments)
                      .HasForeignKey(x => x.StudentId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => x.StudentId);
                entity.HasIndex(x => x.PaidAt);

                entity.Property(x => x.RowVersion)
                      .IsRowVersion()
                      .IsConcurrencyToken();
            });

            // =========================================================
            // AttendanceSession
            // =========================================================
            modelBuilder.Entity<AttendanceSession>(b =>
            {
                b.HasKey(x => x.Id);
                b.Property(x => x.Title).HasMaxLength(300).IsUnicode();
                b.Property(x => x.Location).HasMaxLength(200).IsUnicode();
                b.Property(x => x.Notes).HasMaxLength(2000).IsUnicode();

                b.Property(x => x.Date).HasColumnType("date");
                b.Property(x => x.StartAt).HasColumnType("datetime2");
                b.Property(x => x.EndAt).HasColumnType("datetime2");

                b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired();
            });

            // =========================================================
            // AttendanceRecord
            // =========================================================
            modelBuilder.Entity<AttendanceRecord>(b =>
            {
                b.HasKey(x => x.Id);

                b.HasOne(r => r.Session)
                 .WithMany(s => s.Records)
                 .HasForeignKey(r => r.SessionId)
                 .OnDelete(DeleteBehavior.Cascade);

                b.HasOne(r => r.Student)
                 .WithMany()
                 .HasForeignKey(r => r.StudentId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.Property(r => r.Status)
                 .HasConversion<byte>()
                 .HasColumnType("tinyint")
                 .HasDefaultValue(AttendanceStatus.Absent);

                b.Property(r => r.LateMinutes).HasColumnType("int").IsRequired(false);
                b.Property(r => r.Note).HasMaxLength(1000).IsUnicode().IsRequired(false);
                b.Property(r => r.CreatedAt).HasColumnType("datetime2").IsRequired();

                // برای گزارش‌ها
                b.HasIndex(r => new { r.SessionId, r.StudentId });
            });

            // =========================================================
            // Security Tables - Indexing (خیلی مهم برای Pagination/Reports)
            // =========================================================
            modelBuilder.Entity<UserSession>(b =>
            {
                b.HasKey(x => x.Id);
                b.HasIndex(x => x.UserId);
                b.HasIndex(x => x.LoginAtUtc);
                b.HasIndex(x => new { x.UserId, x.LoginAtUtc });
            });

            modelBuilder.Entity<LoginAttempt>(b =>
            {
                b.ToTable("LoginAttempts");

                b.HasKey(x => x.Id);

                // FK اختیاری به AppUser
                b.HasOne(x => x.User)
                 .WithMany()
                 .HasForeignKey(x => x.UserId)
                 .OnDelete(DeleteBehavior.SetNull);

                // نوع زمان
                b.Property(x => x.AtUtc)
                 .HasColumnType("datetime2")
                 .IsRequired();

                // مقادیر پیش‌فرض امن (در SQL)
                b.Property(x => x.Type)
                 .HasMaxLength(16)
                 .HasDefaultValue("Password")
                 .IsRequired();

                b.Property(x => x.Result)
                 .HasMaxLength(16)
                 .HasDefaultValue("Failed")
                 .IsRequired();

                b.Property(x => x.Ip).HasMaxLength(64);
                b.Property(x => x.UserAgent).HasMaxLength(512);

                b.Property(x => x.AtShamsi)
                 .HasMaxLength(32);

                b.Property(x => x.NetworkSuspectReason)
                 .HasMaxLength(256);

                // ایندکس‌های مهم برای گزارش/صفحه‌بندی
                b.HasIndex(x => x.AtUtc);
                b.HasIndex(x => x.UserId);
                b.HasIndex(x => x.UserName);
                b.HasIndex(x => new { x.UserId, x.AtUtc });
                b.HasIndex(x => new { x.Result, x.AtUtc });
                b.HasIndex(x => new { x.Type, x.AtUtc });
            });

            modelBuilder.Entity<AuditEvent>(b =>
            {
                b.ToTable("AuditEvents");
                b.HasKey(x => x.Id);

                // Identity UserId معمولاً nvarchar(450) است
                b.Property(x => x.UserId)
                    .HasMaxLength(450)
                    .IsRequired(false);

                b.Property(x => x.UserName)
                    .HasMaxLength(64)
                    .IsRequired(false);

                b.Property(x => x.Role)
                    .HasMaxLength(64)
                    .IsRequired(false);

                b.Property(x => x.Category)
                    .HasMaxLength(64)
                    .IsRequired()
                    .HasDefaultValue("Action");

                b.Property(x => x.Action)
                    .HasMaxLength(64)
                    .IsRequired();

                b.Property(x => x.Method)
                    .HasMaxLength(16)
                    .IsRequired()
                    .HasDefaultValue("GET");

                b.Property(x => x.Path)
                    .HasMaxLength(256)
                    .IsRequired();

                b.Property(x => x.Ip)
                    .HasMaxLength(64)
                    .IsRequired();

                b.Property(x => x.UserAgent)
                    .HasMaxLength(512)
                    .IsRequired();

                b.Property(x => x.AtUtc)
                    .HasColumnType("datetime2")
                    .IsRequired();

                b.Property(x => x.AtShamsi)
                    .HasMaxLength(32)
                    .IsRequired();

                b.Property(x => x.Data)
                    .HasMaxLength(1024)
                    .IsRequired(false);

                // ---------------- Indexes (برای گزارش‌گیری سریع) ----------------
                b.HasIndex(x => x.AtUtc);
                b.HasIndex(x => x.UserId);
                b.HasIndex(x => x.Action);
                b.HasIndex(x => x.Category);

                // ترکیبی‌ها
                b.HasIndex(x => new { x.UserId, x.AtUtc });
                b.HasIndex(x => new { x.Action, x.AtUtc });
                b.HasIndex(x => new { x.Category, x.AtUtc });
            });


            // =========================================================
            // Global Query Filter for Soft Delete (ISoftDelete)
            // =========================================================
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;
                if (typeof(ISoftDelete).IsAssignableFrom(clrType))
                {
                    var parameter = Expression.Parameter(clrType, "e");
                    var prop = Expression.Property(parameter, nameof(ISoftDelete.IsActive));
                    var condition = Expression.Equal(prop, Expression.Constant(true));
                    var lambda = Expression.Lambda(condition, parameter); // LambdaExpression

                    modelBuilder.Entity(clrType).HasQueryFilter(lambda);
                }
            }
        }
    }


    //public class ApplicationDbContext : IdentityDbContext<AppUser>
    //{
    //    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    //    public DbSet<Student> Students { get; set; } = null!;
    //    public DbSet<Teacher> Teachers { get; set; } = null!;
    //    public DbSet<Class> Classes { get; set; } = null!;
    //    public DbSet<StudentPayment> StudentPayments { get; set; } = null!;
    //    public DbSet<AttendanceSession> AttendanceSessions { get; set; } = null!;
    //    public DbSet<AttendanceRecord> AttendanceRecords { get; set; } = null!;
    //    public DbSet<UserSession> UserSessions => Set<UserSession>();
    //    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    //    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();


    //    protected override void OnModelCreating(ModelBuilder modelBuilder)
    //    {
    //        base.OnModelCreating(modelBuilder);

    //        // ---------- گذاری جهت بالابردن کلیه جستجوها و گزارشات Index عملیات  ----------
    //        modelBuilder.Entity<StudentPayment>().HasIndex(x => x.StudentId);
    //        modelBuilder.Entity<Student>().HasIndex(x => x.NationalCode);
    //        modelBuilder.Entity<Student>().HasIndex(x => x.LastName);


    //        // ---------- عملیات محاسبه جدول پرداختی ها ----------
    //        modelBuilder.Entity<StudentPayment>(entity =>
    //        {
    //            entity.ToTable("StudentPayments");
    //            entity.HasKey(x => x.Id);

    //            entity.Property(x => x.Amount)
    //                  .HasColumnType("decimal(18,0)")
    //                  .IsRequired();

    //            entity.Property(x => x.PaidAt).IsRequired();

    //            entity.Property(x => x.Note).HasMaxLength(500);

    //            entity.HasOne(x => x.Student)
    //                  .WithMany(s => s.Payments)
    //                  .HasForeignKey(x => x.StudentId)
    //                  .OnDelete(DeleteBehavior.Cascade);

    //            entity.HasIndex(x => x.StudentId);
    //            entity.HasIndex(x => x.PaidAt);

    //            entity.Property(x => x.RowVersion)
    //                  .IsRowVersion()
    //                  .IsConcurrencyToken();
    //        });

    //        modelBuilder.Entity<Student>(entity =>
    //        {
    //            entity.Property(e => e.PaymentStatus)
    //                  .HasConversion<byte>()
    //                  .HasColumnType("tinyint")
    //                  .HasDefaultValue(PaymentStatus.Unpaid);

    //            entity.Property(e => e.ApprovedSixMonthTuition)
    //                  .HasColumnType("decimal(18,0)");

    //            entity.Property(e => e.PaidAmountSoFar)
    //                  .HasColumnType("decimal(18,0)");
    //        });

    //        // ---------- AttendanceSession mapping ----------
    //        modelBuilder.Entity<AttendanceSession>(b =>
    //        {
    //            b.HasKey(x => x.Id);
    //            b.Property(x => x.Title).HasMaxLength(300).IsUnicode();
    //            b.Property(x => x.Location).HasMaxLength(200).IsUnicode();
    //            b.Property(x => x.Notes).HasMaxLength(2000).IsUnicode();

    //            b.Property(x => x.Date).HasColumnType("date");
    //            b.Property(x => x.StartAt).HasColumnType("datetime2");
    //            b.Property(x => x.EndAt).HasColumnType("datetime2");

    //            b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired();
    //        });

    //        // ---------- Student: Unique Index for NationalCode ----------
    //        modelBuilder.Entity<Student>()
    //            .HasIndex(s => s.NationalCode)
    //            .IsUnique()
    //            .HasFilter("[NationalCode] IS NOT NULL AND [IsActive] = 1");

    //        // ---------- AttendanceRecord mapping ----------
    //        modelBuilder.Entity<AttendanceRecord>(b =>
    //        {
    //            b.HasKey(x => x.Id);

    //            // توجه: SessionId باید با نوع PK AttendanceSession.Id سازگار باشد (long)
    //            b.HasOne(r => r.Session)
    //             .WithMany(s => s.Records)
    //             .HasForeignKey(r => r.SessionId)
    //             .OnDelete(DeleteBehavior.Cascade);

    //            b.HasOne(r => r.Student)
    //             .WithMany()
    //             .HasForeignKey(r => r.StudentId)
    //             .OnDelete(DeleteBehavior.Restrict);

    //            // نگاشت enum -> tinyint (provider) و مقدار پیش‌فرض به صورت enum (CLR)
    //            b.Property(r => r.Status)
    //             .HasConversion<byte>()
    //             .HasColumnType("tinyint")
    //             .HasDefaultValue(AttendanceStatus.Absent); // <- مقدار از نوع enum (نه byte)

    //            b.Property(r => r.LateMinutes).HasColumnType("int").IsRequired(false);
    //            b.Property(r => r.Note).HasMaxLength(1000).IsUnicode().IsRequired(false);
    //            b.Property(r => r.CreatedAt).HasColumnType("datetime2").IsRequired();
    //        });

    //        // ---------- Student mapping (PaymentStatus fix here) ----------
    //        modelBuilder.Entity<Student>(entity =>
    //        {
    //            entity.Property(e => e.BirthDate)
    //                  .HasColumnType("datetime2");

    //            entity.Property(e => e.EntryDate)
    //                  .HasColumnType("datetime2");

    //            // نگاشت enum PaymentStatus -> tinyint
    //            entity.Property(e => e.PaymentStatus)
    //                  .HasConversion<byte>()
    //                  .HasColumnType("tinyint")
    //                  .HasDefaultValue(PaymentStatus.Unpaid); // <-- مهم: مقدار enum (CLR) نه byte

    //            entity.Property(e => e.WorkgroupName)
    //                  .HasMaxLength(200);
    //        });

    //        // --------- Global Query Filter for Soft Delete ----------
    //        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
    //        {
    //            var clrType = entityType.ClrType;
    //            if (typeof(ISoftDelete).IsAssignableFrom(clrType))
    //            {
    //                var parameter = Expression.Parameter(clrType, "e");
    //                var prop = Expression.Property(parameter, nameof(ISoftDelete.IsActive));
    //                var condition = Expression.Equal(prop, Expression.Constant(true));
    //                var lambda = Expression.Lambda(condition, parameter);

    //                modelBuilder.Entity(clrType).HasQueryFilter(lambda);
    //            }
    //        }

    //        // ---------- Optional: Configure RowVersion for Student ----------
    //        modelBuilder.Entity<Student>()
    //            .Property(s => s.RowVersion)
    //            .IsRowVersion()
    //            .IsConcurrencyToken();
    //    }
    //}
}
