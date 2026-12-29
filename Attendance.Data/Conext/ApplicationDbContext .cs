using Attendance.Data.Conext.Configurations;
using Attendance.Data.Entities;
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

        // =========================================================
        // NEW: Student Tuition Periods
        // =========================================================
        public DbSet<StudentTuitionPeriod> StudentTuitionPeriods { get; set; } = null!;
        // =========================================================
        // END NEW: Student Tuition Periods
        // =========================================================

        public DbSet<AttendanceSession> AttendanceSessions { get; set; } = null!;
        public DbSet<AttendanceRecord> AttendanceRecords { get; set; } = null!;

        // =============================================================
        // Security Entities
        // =============================================================

        public DbSet<UserSession> UserSessions { get; set; } = null!;

        public DbSet<LoginAttempt> LoginAttempts { get; set; } = null!;

        public DbSet<AuditEvent> AuditEvents { get; set; } = null!;

        // =============================================================
        // Attendance-Mobile v1.0
        // API-03.3 - Refresh Token Entity
        // =============================================================

        public DbSet<UserRefreshToken> UserRefreshTokens { get; set; } = null!;

        // =============================================================
        // Attendance-Mobile v1.0
        // API-04.3.4 - OTP Challenge Entity
        // =============================================================

        public DbSet<MobileOtpChallenge> MobileOtpChallenges { get; set; } = null!;

        // =============================================================
        // Attendance-Mobile v1.0
        // API-04.3.9 - OTP Rate Limiting
        // =============================================================

        public DbSet<MobileOtpRateLimitEntry> MobileOtpRateLimitEntries {get; set; } = null!;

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

                // =====================================================
                // NEW: StudentPayment -> StudentTuitionPeriod
                // =====================================================

                entity.HasOne(x => x.StudentTuitionPeriod)
                      .WithMany(p => p.Payments)
                      .HasForeignKey(x => x.StudentTuitionPeriodId)
                      .OnDelete(DeleteBehavior.NoAction);

                // =====================================================
                // END NEW
                // =====================================================

                entity.HasIndex(x => x.StudentId);
                entity.HasIndex(x => x.PaidAt);

                // =====================================================
                // NEW: Index for period-based payment reports
                // =====================================================

                entity.HasIndex(x => x.StudentTuitionPeriodId);

                entity.HasIndex(x => new
                {
                    x.StudentId,
                    x.StudentTuitionPeriodId
                });

                // =====================================================
                // END NEW
                // =====================================================

                entity.Property(x => x.RowVersion)
                      .IsRowVersion()
                      .IsConcurrencyToken();
            });

            // =========================================================
            // NEW: StudentTuitionPeriod
            // =========================================================
            modelBuilder.Entity<StudentTuitionPeriod>(entity =>
            {
                entity.ToTable("StudentTuitionPeriods");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.PersianYear)
                      .IsRequired();

                entity.Property(x => x.HalfYear)
                      .HasColumnType("tinyint")
                      .IsRequired();

                entity.Property(x => x.ApprovedAmount)
                      .HasColumnType("decimal(18,0)")
                      .IsRequired();

                entity.Property(x => x.ApprovedAt)
                      .HasColumnType("datetime2")
                      .IsRequired();

                // -----------------------------------------------------
                // Student -> TuitionPeriods
                //
                // با Hard Delete دانش‌آموز، دوره‌های مالی همان دانش‌آموز
                // نیز حذف می‌شوند.
                // -----------------------------------------------------
                entity.HasOne(x => x.Student)
                      .WithMany(s => s.TuitionPeriods)
                      .HasForeignKey(x => x.StudentId)
                      .OnDelete(DeleteBehavior.Cascade);

                // -----------------------------------------------------
                // هر دانش‌آموز در هر سال و هر نیم‌سال فقط یک
                // مصوبه شهریه می‌تواند داشته باشد.
                // -----------------------------------------------------
                entity.HasIndex(x => new
                {
                    x.StudentId,
                    x.PersianYear,
                    x.HalfYear
                })
                .IsUnique();

                // برای گزارش‌گیری دوره‌ای کل سیستم
                entity.HasIndex(x => new
                {
                    x.PersianYear,
                    x.HalfYear
                });

                // -----------------------------------------------------
                // HalfYear فقط می‌تواند 1 یا 2 باشد.
                // -----------------------------------------------------
                entity.ToTable(
                    "StudentTuitionPeriods",
                    tableBuilder =>
                    {
                        tableBuilder.HasCheckConstraint(
                            "CK_StudentTuitionPeriods_HalfYear",
                            "[HalfYear] IN (1, 2)"
                        );

                        tableBuilder.HasCheckConstraint(
                            "CK_StudentTuitionPeriods_ApprovedAmount",
                            "[ApprovedAmount] >= 0"
                        );
                    });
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

                //b.Property(r => r.Status)
                // .HasConversion<byte>()
                // .HasColumnType("tinyint")
                // .HasDefaultValue(AttendanceStatus.Absent);

                b.Property(r => r.Status)
                 .HasConversion<byte>()
                 .HasColumnType("tinyint")
                 .HasDefaultValue(AttendanceStatus.Absent)
                 .HasSentinel(AttendanceStatus.Absent);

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


            // =============================================================
            // Attendance-Mobile v1.0
            // API-03.3 - UserSession Mobile Configuration
            // =============================================================

            modelBuilder.Entity<UserSession>(entity =>
            {
                // =========================================================
                // Client Type
                // =========================================================

                entity.Property(x => x.ClientType)
                    .HasColumnType("nvarchar(16)")
                    .HasMaxLength(16)
                    .IsRequired()
                    .HasDefaultValue("Web");

                // =========================================================
                // Device Information
                // =========================================================

                entity.Property(x => x.DeviceId)
                    .HasColumnType("nvarchar(128)")
                    .HasMaxLength(128)
                    .IsRequired(false);

                entity.Property(x => x.DeviceName)
                    .HasColumnType("nvarchar(128)")
                    .HasMaxLength(128)
                    .IsRequired(false);

                entity.Property(x => x.AppVersion)
                    .HasColumnType("nvarchar(32)")
                    .HasMaxLength(32)
                    .IsRequired(false);

                // =========================================================
                // Mobile Session Indexes
                // =========================================================

                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.ClientType,
                    x.LogoutAtUtc
                })
                .HasDatabaseName(
                    "IX_UserSessions_UserId_ClientType_LogoutAtUtc");

                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.DeviceId
                })
                .HasDatabaseName(
                    "IX_UserSessions_UserId_DeviceId")
                .HasFilter("[DeviceId] IS NOT NULL");

                // =========================================================
                // Database Check Constraints
                // =========================================================

                entity.ToTable("UserSessions", tableBuilder =>
                {
                    tableBuilder.HasCheckConstraint(
                        "CK_UserSessions_ClientType",
                        "[ClientType] IN (N'Web', N'Mobile')");
                });
            });

            // =============================================================
            // Attendance-Mobile v1.0
            // API-03.3 - UserRefreshToken Configuration
            // =============================================================

            modelBuilder.Entity<UserRefreshToken>(entity =>
            {
                // =========================================================
                // Table and Primary Key
                // =========================================================

                entity.ToTable("UserRefreshTokens");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .ValueGeneratedOnAdd();

                // =========================================================
                // User Session Identifier
                // =========================================================

                entity.Property(x => x.UserSessionId)
                    .IsRequired();

                // =========================================================
                // Token Hash
                // SHA-256 / Hexadecimal / 64 Characters
                // =========================================================

                entity.Property(x => x.TokenHash)
                    .HasColumnType("varchar(64)")
                    .HasMaxLength(64)
                    .IsUnicode(false)
                    .IsRequired();

                // =========================================================
                // Token Lifetime - UTC
                // =========================================================

                entity.Property(x => x.CreatedAtUtc)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.ExpiresAtUtc)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.RevokedAtUtc)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                // =========================================================
                // Revocation Information
                // =========================================================

                entity.Property(x => x.RevocationReason)
                    .HasColumnType("nvarchar(64)")
                    .HasMaxLength(64)
                    .IsRequired(false);

                // =========================================================
                // Token Rotation
                // =========================================================

                entity.Property(x => x.ReplacedByTokenId)
                    .IsRequired(false);

                // =========================================================
                // Optimistic Concurrency
                // =========================================================

                entity.Property(x => x.RowVersion)
                    .IsRowVersion()
                    .IsConcurrencyToken()
                    .IsRequired();

                // =========================================================
                // Relationship: UserSession -> UserRefreshTokens
                // One-to-Many
                // =========================================================

                entity.HasOne(x => x.UserSession)
                    .WithMany(x => x.RefreshTokens)
                    .HasForeignKey(x => x.UserSessionId)
                    .OnDelete(DeleteBehavior.NoAction);

                // =========================================================
                // Relationship: Refresh Token Rotation
                // Self-Referencing Foreign Key
                // =========================================================

                entity.HasOne(x => x.ReplacedByToken)
                    .WithMany()
                    .HasForeignKey(x => x.ReplacedByTokenId)
                    .OnDelete(DeleteBehavior.NoAction);

                // =========================================================
                // Unique Token Hash Index
                // =========================================================

                entity.HasIndex(x => x.TokenHash)
                    .IsUnique()
                    .HasDatabaseName(
                        "UX_UserRefreshTokens_TokenHash");

                // =========================================================
                // Session Token Lookup Index
                // =========================================================

                entity.HasIndex(x => new
                {
                    x.UserSessionId,
                    x.RevokedAtUtc,
                    x.ExpiresAtUtc
                })
                .HasDatabaseName(
                    "IX_UserRefreshTokens_Session_Revoked_Expires");

                // =========================================================
                // Token Expiration Index
                // =========================================================

                entity.HasIndex(x => x.ExpiresAtUtc)
                    .HasDatabaseName(
                        "IX_UserRefreshTokens_ExpiresAtUtc");

                // =========================================================
                // Token Rotation Chain Index
                // =========================================================

                entity.HasIndex(x => x.ReplacedByTokenId)
                    .IsUnique()
                    .HasFilter("[ReplacedByTokenId] IS NOT NULL")
                    .HasDatabaseName(
                        "UX_UserRefreshTokens_ReplacedByTokenId");

                // =========================================================
                // Database Check Constraints
                // =========================================================

                entity.ToTable("UserRefreshTokens", tableBuilder =>
                {
                    // Token hash must contain exactly 64 hexadecimal chars.

                    tableBuilder.HasCheckConstraint(
                        "CK_UserRefreshTokens_TokenHash",
                        "DATALENGTH([TokenHash]) = 64 AND " +
                        "[TokenHash] COLLATE Latin1_General_100_BIN2 " +
                        "NOT LIKE '%[^0-9A-F]%'");

                    // Expiration must occur after token creation.

                    tableBuilder.HasCheckConstraint(
                        "CK_UserRefreshTokens_Expiration",
                        "[ExpiresAtUtc] > [CreatedAtUtc]");

                    // Revocation cannot occur before token creation.

                    tableBuilder.HasCheckConstraint(
                        "CK_UserRefreshTokens_RevocationDate",
                        "[RevokedAtUtc] IS NULL OR " +
                        "[RevokedAtUtc] >= [CreatedAtUtc]");

                    // A token cannot replace itself.

                    tableBuilder.HasCheckConstraint(
                        "CK_UserRefreshTokens_SelfReplacement",
                        "[ReplacedByTokenId] IS NULL OR " +
                        "[ReplacedByTokenId] <> [Id]");

                    // A replaced token must already be revoked.

                    tableBuilder.HasCheckConstraint(
                        "CK_UserRefreshTokens_RotationState",
                        "[ReplacedByTokenId] IS NULL OR " +
                        "[RevokedAtUtc] IS NOT NULL");
                });
            });

            // =============================================================
            // Attendance-Mobile v1.0
            // API-04.3.4 - OTP Challenge Configuration
            // =============================================================

            modelBuilder.ApplyConfiguration(
                new Attendance.Data.Conext.Configurations
                    .MobileOtpChallengeConfiguration()
            );

            // =============================================================
            // Attendance-Mobile v1.0
            // API-04.3.9 - OTP Rate Limiting Configuration
            // =============================================================

            modelBuilder.ApplyConfiguration(
                new MobileOtpRateLimitEntryConfiguration());

            // =====================================================
            // Global Query Filter for Soft Delete (ISoftDelete)
            // Attendance-EFCore-Validation v1.0
            // =====================================================

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;

                // =================================================
                // Student uses Explicit Filtering.
                // Preserve historical attendance and financial data.
                // =================================================
                if (clrType == typeof(Student))
                    continue;

                // =================================================
                // Preserve Global Query Filter for other entities.
                // =================================================
                if (typeof(ISoftDelete).IsAssignableFrom(clrType))
                {
                    var parameter = Expression.Parameter(clrType, "e");

                    var prop = Expression.Property(
                        parameter,
                        nameof(ISoftDelete.IsActive));

                    var condition = Expression.Equal(
                        prop,
                        Expression.Constant(true));

                    var lambda = Expression.Lambda(condition, parameter);

                    modelBuilder.Entity(clrType).HasQueryFilter(lambda);
                }
            }
        }
    }
}
