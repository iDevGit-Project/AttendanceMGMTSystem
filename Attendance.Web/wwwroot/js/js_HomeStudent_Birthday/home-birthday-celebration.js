(function () {
    "use strict";

    // =========================================================
    // تنظیمات Celebration
    // =========================================================

    // مدت کلی فعال بودن سیستم Celebration
    const CELEBRATION_DURATION = 120000; // 2 دقیقه

    // مدت تولید Confetti
    // بعد از این زمان تولید کاغذ جدید متوقف می‌شود،
    // ولی کاغذهای موجود به صورت طبیعی پایین می‌ریزند.
    const CONFETTI_EMIT_DURATION = 12000; // 12 ثانیه

    // مدت نمایش کارت تبریک
    const MESSAGE_DURATION = 7000; // 7 ثانیه

    // کلید LocalStorage
    const STORAGE_KEY_PREFIX =
        "attendance-birthday-celebration";

    // مسیر تصویر پیش‌فرض دانش‌آموز
    const DEFAULT_STUDENT_PHOTO =
        "/uploads/students/default.png";


    // =========================================================
    // دریافت داده‌های تولد از Index.cshtml
    // =========================================================
    const dataElement =
        document.getElementById("studentBirthdaysData");

    if (!dataElement) {
        return;
    }


    let birthdays = [];

    try {

        birthdays =
            JSON.parse(
                dataElement.textContent || "[]"
            );

    } catch (error) {

        console.error(
            "Birthday celebration data parse error:",
            error
        );

        return;
    }


    if (!Array.isArray(birthdays) || birthdays.length === 0) {
        return;
    }


    // =========================================================
    // Escape HTML
    // =========================================================
    function escapeHtml(value) {

        return String(value ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#039;");
    }


    // =========================================================
    // تبدیل اعداد انگلیسی به فارسی
    // =========================================================
    function toFaNumber(value) {

        return String(value)
            .replace(/0/g, "۰")
            .replace(/1/g, "۱")
            .replace(/2/g, "۲")
            .replace(/3/g, "۳")
            .replace(/4/g, "۴")
            .replace(/5/g, "۵")
            .replace(/6/g, "۶")
            .replace(/7/g, "۷")
            .replace(/8/g, "۸")
            .replace(/9/g, "۹");
    }


    // =========================================================
    // دریافت تاریخ شمسی امروز
    // =========================================================
    function getTodayPersian() {

        const formatter =
            new Intl.DateTimeFormat(
                "en-US-u-ca-persian",
                {
                    year: "numeric",
                    month: "numeric",
                    day: "numeric",
                    timeZone: "Asia/Tehran"
                }
            );

        const parts =
            formatter.formatToParts(
                new Date()
            );

        let year = 0;
        let month = 0;
        let day = 0;


        parts.forEach(part => {

            if (part.type === "year") {
                year =
                    parseInt(
                        part.value,
                        10
                    );
            }

            if (part.type === "month") {
                month =
                    parseInt(
                        part.value,
                        10
                    );
            }

            if (part.type === "day") {
                day =
                    parseInt(
                        part.value,
                        10
                    );
            }

        });


        return {
            year,
            month,
            day
        };
    }


    // =========================================================
    // بررسی Reduce Motion
    // =========================================================
    function prefersReducedMotion() {

        return (
            window.matchMedia &&
            window.matchMedia(
                "(prefers-reduced-motion: reduce)"
            ).matches
        );
    }


    // =========================================================
    // دانش‌آموزان متولد امروز
    // =========================================================
    const today =
        getTodayPersian();


    const todayBirthdays =
        birthdays.filter(student => {

            return (
                Number(student.birthMonth) ===
                Number(today.month) &&

                Number(student.birthDay) ===
                Number(today.day)
            );
        });


    // اگر امروز تولدی وجود ندارد
    if (todayBirthdays.length === 0) {
        return;
    }


    // =========================================================
    // ساخت Signature روز
    //
    // مثال:
    // attendance-birthday-celebration-1405-07-08
    // =========================================================
    const celebrationStorageKey =
        `${STORAGE_KEY_PREFIX}-` +
        `${today.year}-` +
        `${String(today.month).padStart(2, "0")}-` +
        `${String(today.day).padStart(2, "0")}`;


    // =========================================================
    // آیا Celebration امروز قبلاً نمایش داده شده؟
    // =========================================================
    function hasCelebrationBeenShown() {

        try {

            return (
                localStorage.getItem(
                    celebrationStorageKey
                ) === "1"
            );

        } catch (error) {

            // اگر LocalStorage در دسترس نبود،
            // اجازه اجرای Celebration داده می‌شود.
            return false;
        }
    }


    // =========================================================
    // ثبت نمایش Celebration
    // =========================================================
    function markCelebrationAsShown() {

        try {

            localStorage.setItem(
                celebrationStorageKey,
                "1"
            );

        } catch (error) {

            // خطای LocalStorage نباید اجرای صفحه را مختل کند.
            console.warn(
                "Birthday celebration localStorage error:",
                error
            );
        }
    }


    // =========================================================
    // اگر قبلاً نمایش داده شده، دیگر اجرا نشود
    // =========================================================
    if (hasCelebrationBeenShown()) {
        return;
    }


    // =========================================================
    // همان ابتدای اجرای Celebration آن را ثبت می‌کنیم.
    //
    // بنابراین Refresh صفحه باعث اجرای دوباره نمی‌شود.
    // =========================================================
    markCelebrationAsShown();


    // =========================================================
    // نمایش کارت تبریک
    // =========================================================
    function showBirthdayMessage() {

        const wrapper =
            document.createElement("div");


        wrapper.id =
            "birthdayCelebrationMessage";


        wrapper.style.position = "fixed";
        wrapper.style.top = "50%";
        wrapper.style.left = "50%";

        wrapper.style.transform =
            "translate(-50%, -50%) scale(0.92)";

        wrapper.style.zIndex = "99991";

        wrapper.style.width =
            "min(92vw, 440px)";

        wrapper.style.pointerEvents =
            "none";

        wrapper.style.opacity = "0";

        wrapper.style.transition =
            "opacity 500ms ease, transform 500ms ease";


        // =====================================================
        // نام دانش‌آموزان
        // =====================================================
        const studentsHtml =
            todayBirthdays
                .map(student => {

                    const fullName =
                        escapeHtml(
                            student.fullName ||
                            `${student.firstName || ""} ${student.lastName || ""}`
                        );


                    const photo =
                        escapeHtml(
                            student.photo ||
                            DEFAULT_STUDENT_PHOTO
                        );


                    const age =
                        student.age !== null &&
                            student.age !== undefined
                            ? toFaNumber(student.age)
                            : "";


                    return `
                <div style="
                    display:flex;
                    flex-direction:column;
                    align-items:center;
                    justify-content:center;
                    width:100%;
                    padding:14px 0 8px 0;
                    text-align:center;
                    font-family:IRANYekan, sans-serif;
                ">

                    <img
                        src="${photo}"
                        alt="${fullName}"
                        style="
                            display:block;
                            width:68px;
                            height:68px;
                            min-width:68px;
                            border-radius:50%;
                            object-fit:cover;
                            margin:0 auto;
                            border:3px solid rgba(255,255,255,.95);
                            box-shadow:0 4px 16px rgba(15,23,42,.14);
                        "
                        onerror="
                            this.onerror=null;
                            this.src='${DEFAULT_STUDENT_PHOTO}';
                        "
                    />

                    <div style="
                        width:100%;
                        margin-top:10px;
                        text-align:center;
                        font-family:IRANYekan, sans-serif;
                        font-weight:800;
                        color:#0f172a;
                        font-size:15px;
                        line-height:1.9;
                    ">
                        ${fullName}
                    </div>

                    ${age
                            ? `
                                <div style="
                                    width:100%;
                                    margin-top:3px;
                                    text-align:center;
                                    font-family:IRANYekan, sans-serif;
                                    font-size:12px;
                                    font-weight:500;
                                    color:#64748b;
                                    line-height:1.8;
                                ">
                                    امروز ${age} ساله شدی
                                </div>
                            `
                            : ""
                        }

                </div>
            `;

                })
                .join("");

        wrapper.innerHTML = `
            <div
                dir="rtl"
                style="
                    background:
                        linear-gradient(
                            145deg,
                            rgba(255,255,255,.98),
                            rgba(240,253,250,.98)
                        );

                    border:
                        1px solid rgba(45,212,191,.45);

                    border-radius:24px;

                    padding:22px;

                    box-shadow:
                        0 24px 70px rgba(15,23,42,.20);

                    backdrop-filter:
                        blur(12px);

                    -webkit-backdrop-filter:
                        blur(12px);

                    font-family:IRANYekan, sans-serif;
                "
            >

                <div style="
                    text-align:center;
                    font-size:38px;
                    margin-bottom:6px;
                ">
                    🎂
                </div>


                <div style="
                    text-align:center;
                    font-size:20px;
                    font-weight:900;
                    color:#0f766e;
                    margin-bottom:4px;
                ">
                    تولد مبارک
                </div>


                <div style="
                    text-align:center;
                    font-size:12px;
                    color:#94a3b8;
                    margin-bottom:12px;
                ">
                    امروز یک روز ویژه است 🎉
                </div>


                <div style="
                    border-top:
                        1px solid rgba(148,163,184,.18);

                    padding-top:4px;
                ">
                    ${studentsHtml}
                </div>

            </div>
        `;


        document.body.appendChild(
            wrapper
        );


        // ورود نرم کارت
        requestAnimationFrame(() => {

            requestAnimationFrame(() => {

                wrapper.style.opacity = "1";

                wrapper.style.transform =
                    "translate(-50%, -50%) scale(1)";
            });
        });


        // خروج کارت
        window.setTimeout(() => {

            wrapper.style.opacity = "0";

            wrapper.style.transform =
                "translate(-50%, -50%) scale(0.96)";


            window.setTimeout(() => {

                wrapper.remove();

            }, 550);

        }, MESSAGE_DURATION);
    }


    // =========================================================
    // Confetti Canvas
    // =========================================================
    function startConfetti() {

        const canvas =
            document.createElement("canvas");


        canvas.id =
            "birthdayCelebrationCanvas";


        canvas.style.position =
            "fixed";

        canvas.style.inset =
            "0";

        canvas.style.width =
            "100%";

        canvas.style.height =
            "100%";

        canvas.style.pointerEvents =
            "none";

        canvas.style.zIndex =
            "99990";


        document.body.appendChild(
            canvas
        );


        const context =
            canvas.getContext(
                "2d",
                {
                    alpha: true
                }
            );


        if (!context) {

            canvas.remove();
            return;
        }


        // =====================================================
        // رنگ‌های Confetti
        // =====================================================
        const colors = [
            "#2563eb",
            "#14b8a6",
            "#f59e0b",
            "#f43f5e",
            "#8b5cf6",
            "#22c55e",
            "#06b6d4",
            "#ec4899"
        ];


        // =====================================================
        // وضعیت داخلی
        // =====================================================
        let particles = [];

        let animationFrameId = null;

        let emissionStopped = false;

        let destroyed = false;

        let lastSpawnTime = 0;

        const startedAt =
            performance.now();


        // =====================================================
        // آیا موبایل است؟
        // =====================================================
        function isMobileViewport() {

            return (
                window.innerWidth <= 768
            );
        }


        // =====================================================
        // تنظیم Canvas بر اساس DPR
        // =====================================================
        function resizeCanvas() {

            const dpr =
                Math.min(
                    window.devicePixelRatio || 1,
                    2
                );


            canvas.width =
                Math.floor(
                    window.innerWidth * dpr
                );


            canvas.height =
                Math.floor(
                    window.innerHeight * dpr
                );


            canvas.style.width =
                `${window.innerWidth}px`;

            canvas.style.height =
                `${window.innerHeight}px`;


            context.setTransform(
                dpr,
                0,
                0,
                dpr,
                0,
                0
            );
        }


        resizeCanvas();


        // =====================================================
        // ساخت Particle
        // =====================================================
        function createParticle(
            initial = false
        ) {

            const width =
                5 + Math.random() * 8;

            const height =
                7 + Math.random() * 11;


            return {

                x:
                    Math.random() *
                    window.innerWidth,

                y:
                    initial
                        ? Math.random() *
                        window.innerHeight *
                        0.45
                        : -20 -
                        Math.random() * 100,

                width,

                height,

                color:
                    colors[
                    Math.floor(
                        Math.random() *
                        colors.length
                    )
                    ],

                velocityX:
                    -0.8 +
                    Math.random() * 1.6,

                velocityY:
                    1.7 +
                    Math.random() * 2.5,

                gravity:
                    0.006 +
                    Math.random() * 0.012,

                rotation:
                    Math.random() *
                    Math.PI *
                    2,

                rotationSpeed:
                    -0.05 +
                    Math.random() * 0.1,

                sway:
                    Math.random() *
                    Math.PI *
                    2,

                swaySpeed:
                    0.015 +
                    Math.random() * 0.025,

                opacity:
                    0.75 +
                    Math.random() * 0.25

            };
        }


        // =====================================================
        // تعداد اولیه Particleها
        // =====================================================
        const initialParticleCount =
            isMobileViewport()
                ? 45
                : 90;


        for (
            let i = 0;
            i < initialParticleCount;
            i++
        ) {

            particles.push(
                createParticle(true)
            );
        }


        // =====================================================
        // رسم Particle
        // =====================================================
        function drawParticle(particle) {

            context.save();


            context.globalAlpha =
                particle.opacity;


            context.translate(
                particle.x,
                particle.y
            );


            context.rotate(
                particle.rotation
            );


            context.fillStyle =
                particle.color;


            context.fillRect(
                -particle.width / 2,
                -particle.height / 2,
                particle.width,
                particle.height
            );


            context.restore();
        }


        // =====================================================
        // بروزرسانی Particle
        // =====================================================
        function updateParticle(particle) {

            particle.velocityY +=
                particle.gravity;


            particle.sway +=
                particle.swaySpeed;


            particle.x +=
                particle.velocityX +
                Math.sin(
                    particle.sway
                ) * 0.45;


            particle.y +=
                particle.velocityY;


            particle.rotation +=
                particle.rotationSpeed;
        }


        // =====================================================
        // پاک‌سازی کامل
        // =====================================================
        function destroy() {

            if (destroyed) {
                return;
            }


            destroyed = true;


            if (animationFrameId !== null) {

                cancelAnimationFrame(
                    animationFrameId
                );

                animationFrameId = null;
            }


            window.removeEventListener(
                "resize",
                resizeCanvas
            );


            document.removeEventListener(
                "visibilitychange",
                handleVisibilityChange
            );


            particles = [];

            context.clearRect(
                0,
                0,
                window.innerWidth,
                window.innerHeight
            );


            canvas.remove();
        }


        // =====================================================
        // Animation Loop
        // =====================================================
        function animate(timestamp) {

            if (destroyed) {
                return;
            }


            // اگر Tab مخفی است،
            // CPU بی‌دلیل مصرف نشود.
            if (document.hidden) {

                animationFrameId =
                    requestAnimationFrame(
                        animate
                    );

                return;
            }


            context.clearRect(
                0,
                0,
                window.innerWidth,
                window.innerHeight
            );


            const elapsed =
                timestamp - startedAt;


            // =================================================
            // بعد از زمان تعیین شده،
            // تولید Confetti جدید متوقف شود.
            // =================================================
            if (
                elapsed >=
                CONFETTI_EMIT_DURATION
            ) {

                emissionStopped = true;
            }


            // =================================================
            // تولید Particle جدید
            // =================================================
            if (!emissionStopped) {

                const spawnInterval =
                    isMobileViewport()
                        ? 95
                        : 55;


                if (
                    timestamp -
                    lastSpawnTime >=
                    spawnInterval
                ) {

                    lastSpawnTime =
                        timestamp;


                    const spawnCount =
                        isMobileViewport()
                            ? 2
                            : 3;


                    for (
                        let i = 0;
                        i < spawnCount;
                        i++
                    ) {

                        particles.push(
                            createParticle(false)
                        );
                    }
                }
            }


            // =================================================
            // Update + Draw
            // =================================================
            for (
                let i =
                    particles.length - 1;

                i >= 0;

                i--
            ) {

                const particle =
                    particles[i];


                updateParticle(
                    particle
                );


                drawParticle(
                    particle
                );


                // خارج شدن از صفحه
                if (
                    particle.y >
                    window.innerHeight +
                    60 ||

                    particle.x < -80 ||

                    particle.x >
                    window.innerWidth +
                    80
                ) {

                    particles.splice(
                        i,
                        1
                    );
                }
            }


            // =================================================
            // اگر تولید تمام شده و هیچ Particle نمانده
            // Canvas حذف شود.
            // =================================================
            if (
                emissionStopped &&
                particles.length === 0
            ) {

                destroy();
                return;
            }


            // محافظ نهایی
            if (
                elapsed >=
                CELEBRATION_DURATION
            ) {

                destroy();
                return;
            }


            animationFrameId =
                requestAnimationFrame(
                    animate
                );
        }


        // =====================================================
        // Resize
        // =====================================================
        window.addEventListener(
            "resize",
            resizeCanvas,
            {
                passive: true
            }
        );


        // =====================================================
        // Visibility
        // =====================================================
        function handleVisibilityChange() {

            // عمداً چیزی Resume/Restart نمی‌کنیم.
            // Loop خودش وضعیت document.hidden را کنترل می‌کند.
        }


        document.addEventListener(
            "visibilitychange",
            handleVisibilityChange
        );


        // =====================================================
        // اجرای Animation
        // =====================================================
        animationFrameId =
            requestAnimationFrame(
                animate
            );


        // =====================================================
        // محافظ نهایی برای Cleanup
        // =====================================================
        window.setTimeout(
            destroy,
            CELEBRATION_DURATION + 1000
        );
    }


    // =========================================================
    // اجرای Celebration
    // =========================================================

    // پیام تبریک همیشه نمایش داده می‌شود.
    showBirthdayMessage();


    // اگر کاربر Reduce Motion فعال کرده باشد،
    // Confetti اجرا نمی‌شود ولی پیام تبریک باقی می‌ماند.
    if (!prefersReducedMotion()) {

        startConfetti();
    }

})();
//(function () {
//    "use strict";

//    // =========================================================
//    // تنظیمات Celebration
//    // =========================================================

//    // مدت کلی فعال بودن سیستم Celebration
//    const CELEBRATION_DURATION = 120000; // 2 دقیقه

//    // مدت تولید Confetti
//    // بعد از این زمان تولید کاغذ جدید متوقف می‌شود،
//    // ولی کاغذهای موجود به صورت طبیعی پایین می‌ریزند.
//    const CONFETTI_EMIT_DURATION = 12000; // 12 ثانیه

//    // مدت نمایش کارت تبریک
//    const MESSAGE_DURATION = 7000; // 7 ثانیه

//    // کلید LocalStorage
//    const STORAGE_KEY_PREFIX =
//        "attendance-birthday-celebration";

//    // مسیر تصویر پیش‌فرض دانش‌آموز
//    const DEFAULT_STUDENT_PHOTO =
//        "/uploads/students/default.png";


//    // =========================================================
//    // دریافت داده‌های تولد از Index.cshtml
//    // =========================================================
//    const dataElement =
//        document.getElementById("studentBirthdaysData");

//    if (!dataElement) {
//        return;
//    }


//    let birthdays = [];

//    try {

//        birthdays =
//            JSON.parse(
//                dataElement.textContent || "[]"
//            );

//    } catch (error) {

//        console.error(
//            "Birthday celebration data parse error:",
//            error
//        );

//        return;
//    }


//    if (!Array.isArray(birthdays) || birthdays.length === 0) {
//        return;
//    }


//    // =========================================================
//    // Escape HTML
//    // =========================================================
//    function escapeHtml(value) {

//        return String(value ?? "")
//            .replace(/&/g, "&amp;")
//            .replace(/</g, "&lt;")
//            .replace(/>/g, "&gt;")
//            .replace(/"/g, "&quot;")
//            .replace(/'/g, "&#039;");
//    }


//    // =========================================================
//    // تبدیل اعداد انگلیسی به فارسی
//    // =========================================================
//    function toFaNumber(value) {

//        return String(value)
//            .replace(/0/g, "۰")
//            .replace(/1/g, "۱")
//            .replace(/2/g, "۲")
//            .replace(/3/g, "۳")
//            .replace(/4/g, "۴")
//            .replace(/5/g, "۵")
//            .replace(/6/g, "۶")
//            .replace(/7/g, "۷")
//            .replace(/8/g, "۸")
//            .replace(/9/g, "۹");
//    }


//    // =========================================================
//    // دریافت تاریخ شمسی امروز
//    // =========================================================
//    function getTodayPersian() {

//        const formatter =
//            new Intl.DateTimeFormat(
//                "en-US-u-ca-persian",
//                {
//                    year: "numeric",
//                    month: "numeric",
//                    day: "numeric"
//                }
//            );

//        const parts =
//            formatter.formatToParts(
//                new Date()
//            );

//        let year = 0;
//        let month = 0;
//        let day = 0;


//        parts.forEach(part => {

//            if (part.type === "year") {
//                year =
//                    parseInt(
//                        part.value,
//                        10
//                    );
//            }

//            if (part.type === "month") {
//                month =
//                    parseInt(
//                        part.value,
//                        10
//                    );
//            }

//            if (part.type === "day") {
//                day =
//                    parseInt(
//                        part.value,
//                        10
//                    );
//            }

//        });


//        return {
//            year,
//            month,
//            day
//        };
//    }


//    // =========================================================
//    // بررسی Reduce Motion
//    // =========================================================
//    function prefersReducedMotion() {

//        return (
//            window.matchMedia &&
//            window.matchMedia(
//                "(prefers-reduced-motion: reduce)"
//            ).matches
//        );
//    }


//    // =========================================================
//    // دانش‌آموزان متولد امروز
//    // =========================================================
//    const today =
//        getTodayPersian();


//    const todayBirthdays =
//        birthdays.filter(student => {

//            return (
//                Number(student.birthMonth) ===
//                Number(today.month) &&

//                Number(student.birthDay) ===
//                Number(today.day)
//            );
//        });


//    // اگر امروز تولدی وجود ندارد
//    if (todayBirthdays.length === 0) {
//        return;
//    }


//    // =========================================================
//    // ساخت Signature روز
//    //
//    // مثال:
//    // attendance-birthday-celebration-1405-07-08
//    // =========================================================
//    const celebrationStorageKey =
//        `${STORAGE_KEY_PREFIX}-` +
//        `${today.year}-` +
//        `${String(today.month).padStart(2, "0")}-` +
//        `${String(today.day).padStart(2, "0")}`;


//    // =========================================================
//    // آیا Celebration امروز قبلاً نمایش داده شده؟
//    // =========================================================
//    function hasCelebrationBeenShown() {

//        try {

//            return (
//                localStorage.getItem(
//                    celebrationStorageKey
//                ) === "1"
//            );

//        } catch (error) {

//            // اگر LocalStorage در دسترس نبود،
//            // اجازه اجرای Celebration داده می‌شود.
//            return false;
//        }
//    }


//    // =========================================================
//    // ثبت نمایش Celebration
//    // =========================================================
//    function markCelebrationAsShown() {

//        try {

//            localStorage.setItem(
//                celebrationStorageKey,
//                "1"
//            );

//        } catch (error) {

//            // خطای LocalStorage نباید اجرای صفحه را مختل کند.
//            console.warn(
//                "Birthday celebration localStorage error:",
//                error
//            );
//        }
//    }


//    // =========================================================
//    // اگر قبلاً نمایش داده شده، دیگر اجرا نشود
//    // =========================================================
//    if (hasCelebrationBeenShown()) {
//        return;
//    }


//    // =========================================================
//    // همان ابتدای اجرای Celebration آن را ثبت می‌کنیم.
//    //
//    // بنابراین Refresh صفحه باعث اجرای دوباره نمی‌شود.
//    // =========================================================
//    markCelebrationAsShown();


//    // =========================================================
//    // نمایش کارت تبریک
//    // =========================================================
//    function showBirthdayMessage() {

//        const wrapper =
//            document.createElement("div");


//        wrapper.id =
//            "birthdayCelebrationMessage";


//        wrapper.style.position = "fixed";
//        wrapper.style.top = "50%";
//        wrapper.style.left = "50%";

//        wrapper.style.transform =
//            "translate(-50%, -50%) scale(0.92)";

//        wrapper.style.zIndex = "99991";

//        wrapper.style.width =
//            "min(92vw, 440px)";

//        wrapper.style.pointerEvents =
//            "none";

//        wrapper.style.opacity = "0";

//        wrapper.style.transition =
//            "opacity 500ms ease, transform 500ms ease";


//        // =====================================================
//        // نام دانش‌آموزان
//        // =====================================================
//        const studentsHtml =
//            todayBirthdays
//                .map(student => {

//                    const fullName =
//                        escapeHtml(
//                            student.fullName ||
//                            `${student.firstName || ""} ${student.lastName || ""}`
//                        );


//                    const photo =
//                        escapeHtml(
//                            student.photo ||
//                            DEFAULT_STUDENT_PHOTO
//                        );


//                    const age =
//                        student.age !== null &&
//                            student.age !== undefined
//                            ? toFaNumber(student.age)
//                            : "";


//                    return `
//                <div style="
//                    display:flex;
//                    flex-direction:column;
//                    align-items:center;
//                    justify-content:center;
//                    width:100%;
//                    padding:14px 0 8px 0;
//                    text-align:center;
//                    font-family:IRANYekan, sans-serif;
//                ">

//                    <img
//                        src="${photo}"
//                        alt="${fullName}"
//                        style="
//                            display:block;
//                            width:68px;
//                            height:68px;
//                            min-width:68px;
//                            border-radius:50%;
//                            object-fit:cover;
//                            margin:0 auto;
//                            border:3px solid rgba(255,255,255,.95);
//                            box-shadow:0 4px 16px rgba(15,23,42,.14);
//                        "
//                        onerror="
//                            this.onerror=null;
//                            this.src='${DEFAULT_STUDENT_PHOTO}';
//                        "
//                    />

//                    <div style="
//                        width:100%;
//                        margin-top:10px;
//                        text-align:center;
//                        font-family:IRANYekan, sans-serif;
//                        font-weight:800;
//                        color:#0f172a;
//                        font-size:15px;
//                        line-height:1.9;
//                    ">
//                        ${fullName}
//                    </div>

//                    ${age
//                            ? `
//                                <div style="
//                                    width:100%;
//                                    margin-top:3px;
//                                    text-align:center;
//                                    font-family:IRANYekan, sans-serif;
//                                    font-size:12px;
//                                    font-weight:500;
//                                    color:#64748b;
//                                    line-height:1.8;
//                                ">
//                                    امروز ${age} ساله شدی
//                                </div>
//                            `
//                            : ""
//                        }

//                </div>
//            `;

//                })
//                .join("");

//        wrapper.innerHTML = `
//            <div
//                dir="rtl"
//                style="
//                    background:
//                        linear-gradient(
//                            145deg,
//                            rgba(255,255,255,.98),
//                            rgba(240,253,250,.98)
//                        );

//                    border:
//                        1px solid rgba(45,212,191,.45);

//                    border-radius:24px;

//                    padding:22px;

//                    box-shadow:
//                        0 24px 70px rgba(15,23,42,.20);

//                    backdrop-filter:
//                        blur(12px);

//                    -webkit-backdrop-filter:
//                        blur(12px);

//                    font-family:IRANYekan, sans-serif;
//                "
//            >

//                <div style="
//                    text-align:center;
//                    font-size:38px;
//                    margin-bottom:6px;
//                ">
//                    🎂
//                </div>


//                <div style="
//                    text-align:center;
//                    font-size:20px;
//                    font-weight:900;
//                    color:#0f766e;
//                    margin-bottom:4px;
//                ">
//                    تولد مبارک
//                </div>


//                <div style="
//                    text-align:center;
//                    font-size:12px;
//                    color:#94a3b8;
//                    margin-bottom:12px;
//                ">
//                    امروز یک روز ویژه است 🎉
//                </div>


//                <div style="
//                    border-top:
//                        1px solid rgba(148,163,184,.18);

//                    padding-top:4px;
//                ">
//                    ${studentsHtml}
//                </div>

//            </div>
//        `;


//        document.body.appendChild(
//            wrapper
//        );


//        // ورود نرم کارت
//        requestAnimationFrame(() => {

//            requestAnimationFrame(() => {

//                wrapper.style.opacity = "1";

//                wrapper.style.transform =
//                    "translate(-50%, -50%) scale(1)";
//            });
//        });


//        // خروج کارت
//        window.setTimeout(() => {

//            wrapper.style.opacity = "0";

//            wrapper.style.transform =
//                "translate(-50%, -50%) scale(0.96)";


//            window.setTimeout(() => {

//                wrapper.remove();

//            }, 550);

//        }, MESSAGE_DURATION);
//    }


//    // =========================================================
//    // Confetti Canvas
//    // =========================================================
//    function startConfetti() {

//        const canvas =
//            document.createElement("canvas");


//        canvas.id =
//            "birthdayCelebrationCanvas";


//        canvas.style.position =
//            "fixed";

//        canvas.style.inset =
//            "0";

//        canvas.style.width =
//            "100%";

//        canvas.style.height =
//            "100%";

//        canvas.style.pointerEvents =
//            "none";

//        canvas.style.zIndex =
//            "99990";


//        document.body.appendChild(
//            canvas
//        );


//        const context =
//            canvas.getContext(
//                "2d",
//                {
//                    alpha: true
//                }
//            );


//        if (!context) {

//            canvas.remove();
//            return;
//        }


//        // =====================================================
//        // رنگ‌های Confetti
//        // =====================================================
//        const colors = [
//            "#2563eb",
//            "#14b8a6",
//            "#f59e0b",
//            "#f43f5e",
//            "#8b5cf6",
//            "#22c55e",
//            "#06b6d4",
//            "#ec4899"
//        ];


//        // =====================================================
//        // وضعیت داخلی
//        // =====================================================
//        let particles = [];

//        let animationFrameId = null;

//        let emissionStopped = false;

//        let destroyed = false;

//        let lastSpawnTime = 0;

//        const startedAt =
//            performance.now();


//        // =====================================================
//        // آیا موبایل است؟
//        // =====================================================
//        function isMobileViewport() {

//            return (
//                window.innerWidth <= 768
//            );
//        }


//        // =====================================================
//        // تنظیم Canvas بر اساس DPR
//        // =====================================================
//        function resizeCanvas() {

//            const dpr =
//                Math.min(
//                    window.devicePixelRatio || 1,
//                    2
//                );


//            canvas.width =
//                Math.floor(
//                    window.innerWidth * dpr
//                );


//            canvas.height =
//                Math.floor(
//                    window.innerHeight * dpr
//                );


//            canvas.style.width =
//                `${window.innerWidth}px`;

//            canvas.style.height =
//                `${window.innerHeight}px`;


//            context.setTransform(
//                dpr,
//                0,
//                0,
//                dpr,
//                0,
//                0
//            );
//        }


//        resizeCanvas();


//        // =====================================================
//        // ساخت Particle
//        // =====================================================
//        function createParticle(
//            initial = false
//        ) {

//            const width =
//                5 + Math.random() * 8;

//            const height =
//                7 + Math.random() * 11;


//            return {

//                x:
//                    Math.random() *
//                    window.innerWidth,

//                y:
//                    initial
//                        ? Math.random() *
//                        window.innerHeight *
//                        0.45
//                        : -20 -
//                        Math.random() * 100,

//                width,

//                height,

//                color:
//                    colors[
//                    Math.floor(
//                        Math.random() *
//                        colors.length
//                    )
//                    ],

//                velocityX:
//                    -0.8 +
//                    Math.random() * 1.6,

//                velocityY:
//                    1.7 +
//                    Math.random() * 2.5,

//                gravity:
//                    0.006 +
//                    Math.random() * 0.012,

//                rotation:
//                    Math.random() *
//                    Math.PI *
//                    2,

//                rotationSpeed:
//                    -0.05 +
//                    Math.random() * 0.1,

//                sway:
//                    Math.random() *
//                    Math.PI *
//                    2,

//                swaySpeed:
//                    0.015 +
//                    Math.random() * 0.025,

//                opacity:
//                    0.75 +
//                    Math.random() * 0.25

//            };
//        }


//        // =====================================================
//        // تعداد اولیه Particleها
//        // =====================================================
//        const initialParticleCount =
//            isMobileViewport()
//                ? 45
//                : 90;


//        for (
//            let i = 0;
//            i < initialParticleCount;
//            i++
//        ) {

//            particles.push(
//                createParticle(true)
//            );
//        }


//        // =====================================================
//        // رسم Particle
//        // =====================================================
//        function drawParticle(particle) {

//            context.save();


//            context.globalAlpha =
//                particle.opacity;


//            context.translate(
//                particle.x,
//                particle.y
//            );


//            context.rotate(
//                particle.rotation
//            );


//            context.fillStyle =
//                particle.color;


//            context.fillRect(
//                -particle.width / 2,
//                -particle.height / 2,
//                particle.width,
//                particle.height
//            );


//            context.restore();
//        }


//        // =====================================================
//        // بروزرسانی Particle
//        // =====================================================
//        function updateParticle(particle) {

//            particle.velocityY +=
//                particle.gravity;


//            particle.sway +=
//                particle.swaySpeed;


//            particle.x +=
//                particle.velocityX +
//                Math.sin(
//                    particle.sway
//                ) * 0.45;


//            particle.y +=
//                particle.velocityY;


//            particle.rotation +=
//                particle.rotationSpeed;
//        }


//        // =====================================================
//        // پاک‌سازی کامل
//        // =====================================================
//        function destroy() {

//            if (destroyed) {
//                return;
//            }


//            destroyed = true;


//            if (animationFrameId !== null) {

//                cancelAnimationFrame(
//                    animationFrameId
//                );

//                animationFrameId = null;
//            }


//            window.removeEventListener(
//                "resize",
//                resizeCanvas
//            );


//            document.removeEventListener(
//                "visibilitychange",
//                handleVisibilityChange
//            );


//            particles = [];

//            context.clearRect(
//                0,
//                0,
//                window.innerWidth,
//                window.innerHeight
//            );


//            canvas.remove();
//        }


//        // =====================================================
//        // Animation Loop
//        // =====================================================
//        function animate(timestamp) {

//            if (destroyed) {
//                return;
//            }


//            // اگر Tab مخفی است،
//            // CPU بی‌دلیل مصرف نشود.
//            if (document.hidden) {

//                animationFrameId =
//                    requestAnimationFrame(
//                        animate
//                    );

//                return;
//            }


//            context.clearRect(
//                0,
//                0,
//                window.innerWidth,
//                window.innerHeight
//            );


//            const elapsed =
//                timestamp - startedAt;


//            // =================================================
//            // بعد از زمان تعیین شده،
//            // تولید Confetti جدید متوقف شود.
//            // =================================================
//            if (
//                elapsed >=
//                CONFETTI_EMIT_DURATION
//            ) {

//                emissionStopped = true;
//            }


//            // =================================================
//            // تولید Particle جدید
//            // =================================================
//            if (!emissionStopped) {

//                const spawnInterval =
//                    isMobileViewport()
//                        ? 95
//                        : 55;


//                if (
//                    timestamp -
//                    lastSpawnTime >=
//                    spawnInterval
//                ) {

//                    lastSpawnTime =
//                        timestamp;


//                    const spawnCount =
//                        isMobileViewport()
//                            ? 2
//                            : 3;


//                    for (
//                        let i = 0;
//                        i < spawnCount;
//                        i++
//                    ) {

//                        particles.push(
//                            createParticle(false)
//                        );
//                    }
//                }
//            }


//            // =================================================
//            // Update + Draw
//            // =================================================
//            for (
//                let i =
//                    particles.length - 1;

//                i >= 0;

//                i--
//            ) {

//                const particle =
//                    particles[i];


//                updateParticle(
//                    particle
//                );


//                drawParticle(
//                    particle
//                );


//                // خارج شدن از صفحه
//                if (
//                    particle.y >
//                    window.innerHeight +
//                    60 ||

//                    particle.x < -80 ||

//                    particle.x >
//                    window.innerWidth +
//                    80
//                ) {

//                    particles.splice(
//                        i,
//                        1
//                    );
//                }
//            }


//            // =================================================
//            // اگر تولید تمام شده و هیچ Particle نمانده
//            // Canvas حذف شود.
//            // =================================================
//            if (
//                emissionStopped &&
//                particles.length === 0
//            ) {

//                destroy();
//                return;
//            }


//            // محافظ نهایی
//            if (
//                elapsed >=
//                CELEBRATION_DURATION
//            ) {

//                destroy();
//                return;
//            }


//            animationFrameId =
//                requestAnimationFrame(
//                    animate
//                );
//        }


//        // =====================================================
//        // Resize
//        // =====================================================
//        window.addEventListener(
//            "resize",
//            resizeCanvas,
//            {
//                passive: true
//            }
//        );


//        // =====================================================
//        // Visibility
//        // =====================================================
//        function handleVisibilityChange() {

//            // عمداً چیزی Resume/Restart نمی‌کنیم.
//            // Loop خودش وضعیت document.hidden را کنترل می‌کند.
//        }


//        document.addEventListener(
//            "visibilitychange",
//            handleVisibilityChange
//        );


//        // =====================================================
//        // اجرای Animation
//        // =====================================================
//        animationFrameId =
//            requestAnimationFrame(
//                animate
//            );


//        // =====================================================
//        // محافظ نهایی برای Cleanup
//        // =====================================================
//        window.setTimeout(
//            destroy,
//            CELEBRATION_DURATION + 1000
//        );
//    }


//    // =========================================================
//    // اجرای Celebration
//    // =========================================================

//    // پیام تبریک همیشه نمایش داده می‌شود.
//    showBirthdayMessage();


//    // اگر کاربر Reduce Motion فعال کرده باشد،
//    // Confetti اجرا نمی‌شود ولی پیام تبریک باقی می‌ماند.
//    if (!prefersReducedMotion()) {

//        startConfetti();
//    }

//})();