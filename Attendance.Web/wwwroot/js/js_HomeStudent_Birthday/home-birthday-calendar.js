(function () {
    "use strict";

    // =========================================================
    // Elements
    // =========================================================
    const grid = document.getElementById("birthdayCalendarGrid");
    const title = document.getElementById("birthdayCalendarTitle");

    const btnPrev = document.getElementById("birthdayCalendarPrev");
    const btnNext = document.getElementById("birthdayCalendarNext");
    const btnToday = document.getElementById("birthdayCalendarToday");

    const selectedDateEl = document.getElementById("birthdaySelectedDate");
    const studentListEl = document.getElementById("birthdayStudentList");
    const birthdayCountEl = document.getElementById("birthdayCount");

    const dataElement = document.getElementById("studentBirthdaysData");
    const calendarWrapper = grid?.closest(".birthday-calendar-wrapper");
    const eventsList = document.getElementById("birthdayEventsList");
    const eventsStatus = document.getElementById("birthdayEventsStatus");
    let calendarRenderId = 0;

    if (!grid || !title || !dataElement) {
        return;
    }


    // =========================================================
    // دریافت اطلاعات دانش‌آموزان
    // =========================================================
    let birthdays = [];

    try {
        birthdays = JSON.parse(dataElement.textContent || "[]");
        if (!Array.isArray(birthdays)) birthdays = [];
    } catch (error) {
        console.error("Birthday data parse error:", error);
        birthdays = [];
    }


    // =========================================================
    // نام ماه‌های شمسی
    // =========================================================
    const persianMonths = [
        "فروردین ماه - ",
        "اردیبهشت ماه - ",
        "خرداد ماه - ",
        "تیر ماه - ",
        "مرداد ماه - ",
        "شهریور ماه - ",
        "مهر ماه - ",
        "آبان ماه - ",
        "آذر ماه - ",
        "دی ماه - ",
        "بهمن ماه - ",
        "اسفند ماه - "
    ];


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
    // دریافت تاریخ شمسی امروز با Intl
    // =========================================================
    function getTodayPersian() {

        const formatter = new Intl.DateTimeFormat(
            "en-US-u-ca-persian",
            {
                year: "numeric",
                month: "numeric",
                day: "numeric",
                timeZone: "Asia/Tehran"
            }
        );

        const parts =
            formatter.formatToParts(new Date());

        let year = 0;
        let month = 0;
        let day = 0;

        parts.forEach(part => {

            if (part.type === "year") {
                year = parseInt(part.value, 10);
            }

            if (part.type === "month") {
                month = parseInt(part.value, 10);
            }

            if (part.type === "day") {
                day = parseInt(part.value, 10);
            }

        });

        return {
            year,
            month,
            day
        };
    }


    let today = getTodayPersian();

    let currentYear = today.year;
    let currentMonth = today.month;


    // =========================================================
    // تبدیل تاریخ شمسی به میلادی
    // =========================================================
    function findGregorianDateForPersian(pYear, pMonth, pDay) {

        // جستجوی محدود در سال میلادی متناظر با ماه شمسی.
        const gregorianYear = pYear + (pMonth >= 10 ? 622 : 621);
        // دی از دسامبر سال قبل آغاز می‌شود.
        const start = new Date(Date.UTC(gregorianYear, pMonth >= 10 ? pMonth - 11 : pMonth + 1, 1));
        const formatter = new Intl.DateTimeFormat("en-US-u-ca-persian", {
            year: "numeric",
            month: "numeric",
            day: "numeric",
            timeZone: "UTC"
        });

        for (let i = 0; i < 100; i++) {
            const candidate = new Date(start.getTime() + i * 86400000);
            const parts = formatter.formatToParts(candidate);
            const get = type => Number(parts.find(part => part.type === type)?.value);

            if (get("year") === pYear &&
                get("month") === pMonth &&
                get("day") === pDay) {
                return candidate;
            }
        }

        return null;
    }


    // =========================================================
    // تعداد روزهای ماه شمسی
    // =========================================================
    function getPersianMonthDays(year, month) {

        if (month >= 1 && month <= 6) {
            return 31;
        }


        if (month >= 7 && month <= 11) {
            return 30;
        }


        // اسفند
        const firstEsfand =
            findGregorianDateForPersian(
                year,
                12,
                1
            );


        const firstNextYear =
            findGregorianDateForPersian(
                year + 1,
                1,
                1
            );


        if (!firstEsfand || !firstNextYear) {
            throw new RangeError("Unable to resolve Esfand length.");
        }


        const diff =
            Math.round(
                (firstNextYear - firstEsfand) /
                (1000 * 60 * 60 * 24)
            );


        return diff;
    }


    // =========================================================
    // index روز هفته
    //
    // JS:
    // Sunday = 0
    // Monday = 1
    // ...
    // Saturday = 6
    //
    // تقویم:
    // Saturday = 0
    // Sunday   = 1
    // ...
    // Friday   = 6
    // =========================================================
    function getSaturdayBasedWeekDay(date) {

        if (!date) {
            throw new RangeError("Unable to resolve Persian calendar date.");
        }


        const jsDay =
            date.getUTCDay();


        return (jsDay + 1) % 7;
    }


    // =========================================================
    // دانش‌آموزان متولد یک روز مشخص
    // =========================================================
    function getBirthdaysForDay(month, day) {

        return birthdays.filter(student =>

            Number(student.birthMonth) === Number(month) &&
            Number(student.birthDay) === Number(day)

        );
    }


    // =========================================================
    // آیا امروز است؟
    // =========================================================
    function isToday(year, month, day) {

        return (
            Number(year) === Number(today.year) &&
            Number(month) === Number(today.month) &&
            Number(day) === Number(today.day)
        );
    }


    // =========================================================
    // نام روز هفته
    // =========================================================
    function getPersianWeekDay(year, month, day) {

        const date =
            findGregorianDateForPersian(
                year,
                month,
                day
            );


        if (!date) {
            return "";
        }


        return new Intl.DateTimeFormat(
            "fa-IR",
            {
                weekday: "long",
                timeZone: "UTC"
            }
        ).format(date);
    }


    // =========================================================
    // Reset اطلاعات روز انتخاب شده
    // =========================================================
    function resetSelectedDayPanel() {

        if (selectedDateEl) {

            selectedDateEl.textContent =
                "یک روز از تقویم را انتخاب کنید.";
        }


        if (birthdayCountEl) {

            birthdayCountEl.textContent = "";

            birthdayCountEl.classList.add("hidden");
            birthdayCountEl.classList.remove("flex");
        }


        if (studentListEl) {

            studentListEl.innerHTML =
                '<div class="birthday-calendar-empty-message">روز مورد نظر را انتخاب کنید.</div>';
        }
    }


    // =========================================================
    // نمایش دانش‌آموزان یک روز
    // =========================================================
    function showBirthdaysForDay(year, month, day) {

        const items =
            getBirthdaysForDay(
                month,
                day
            );


        const weekDay =
            getPersianWeekDay(
                year,
                month,
                day
            );


        if (selectedDateEl) {

            selectedDateEl.textContent =
                `${weekDay} ${toFaNumber(day)} ${persianMonths[month - 1]} ${toFaNumber(year)}`;
        }


        // =====================================================
        // تعداد تولد
        // =====================================================
        if (birthdayCountEl) {

            if (items.length > 0) {

                birthdayCountEl.textContent =
                    `${toFaNumber(items.length)} مورد`;

                birthdayCountEl.classList.remove("hidden");
                birthdayCountEl.classList.add("flex");

            } else {

                birthdayCountEl.textContent = "";

                birthdayCountEl.classList.add("hidden");
                birthdayCountEl.classList.remove("flex");
            }

        }


        if (!studentListEl) {
            return;
        }


        // =====================================================
        // اگر تولدی وجود ندارد
        // =====================================================
        if (!items.length) {

            studentListEl.innerHTML =
                '<div class="birthday-calendar-empty-message">تولدی برای این روز ثبت نشده است.</div>';

            return;
        }


        // =====================================================
        // کارت دانش‌آموزان
        // =====================================================
        studentListEl.innerHTML =
            items.map(student => {

                const photo =
                    student.photo ||
                    "/uploads/students/default.png";


                const fullName =
                    escapeHtml(
                        student.fullName ||
                        `${student.firstName || ""} ${student.lastName || ""}`
                    );


                const age =
                    student.age !== null &&
                        student.age !== undefined
                        ? toFaNumber(student.age)
                        : "—";


                const birthDate =
                    student.birthDateShamsi
                        ? toFaNumber(student.birthDateShamsi)
                        : "ثبت نشده";


                return `

                    <div class="birthday-student-card">

                        <div class="birthday-student-card-inner">

                            <img
                                src="${escapeHtml(photo)}"
                                alt="${fullName}"
                                class="birthday-student-photo"
                                loading="lazy"
                                onerror="this.onerror=null;this.src='/uploads/students/default.png';"
                            />


                            <div class="birthday-student-info">

                                <div class="birthday-student-name">
                                    ${fullName}
                                </div>


                                <div class="birthday-student-meta">

                                    <span class="birthday-student-badge">
                                        تولد مبارک
                                    </span>


                                    <span class="birthday-student-age">
                                        ${age} سالگی
                                    </span>

                                </div>


                                <div class="birthday-student-date">

                                    تاریخ تولد:
                                    ${birthDate}

                                </div>

                            </div>

                        </div>

                    </div>
                `;

            }).join("");
    }


    // =========================================================
    // انتخاب ظاهری روز
    // =========================================================
    function selectDayButton(button) {

        grid
            .querySelectorAll("[data-calendar-day]")
            .forEach(item => {

                item.classList.remove("is-selected");
                item.setAttribute("aria-pressed", "false");

            });


        if (button) {

            button.classList.add("is-selected");
            button.setAttribute("aria-pressed", "true");
        }

        eventsList?.querySelectorAll("[data-event-day]").forEach(row => {
            row.setAttribute("aria-pressed",
                String(row.dataset.eventDay === button?.dataset.calendarDay));
        });
    }


    // =========================================================
    // Render Calendar
    // =========================================================
    // =========================================================
    // مناسبت‌های سال و تعطیلات رسمی — بارگذاری غیرمسدودکننده
    // =========================================================
    async function updateCalendarEvents(year, month, renderId, firstWeekDay) {
        if (!eventsList || !eventsStatus) return;

        eventsList.replaceChildren();
        eventsStatus.textContent = "در حال دریافت مناسبت‌ها...";

        let result;
        try {
            result = await window.AttendanceCalendarEvents?.loadYear(
                calendarWrapper?.dataset.calendarDataBase, year);
        } catch {
            result = null;
        }

        // پاسخ قدیمی پس از پیمایش سریع ماه نباید روی ماه جدید اعمال شود.
        if (renderId !== calendarRenderId ||
            year !== currentYear || month !== currentMonth) return;

        if (!result || result.status !== "ready") {
            eventsStatus.textContent = result?.status === "unavailable"
                ? "اطلاعات مناسبت‌های این سال هنوز موجود نیست. جمعه‌ها و تولدها همچنان نمایش داده می‌شوند."
                : "دریافت مناسبت‌ها ممکن نشد. جمعه‌ها و تولدها همچنان نمایش داده می‌شوند.";
            return;
        }

        const days = Array.from(result.days.values())
            .filter(item => item.month === month)
            .sort((a, b) => a.day - b.day);

        eventsStatus.textContent = days.length ? "" : "مناسبتی برای این ماه ثبت نشده است.";

        for (const item of days) {
            const button = grid.querySelector('[data-calendar-day="' + item.day + '"]');
            if (!button) continue;
            const isFriday = (firstWeekDay + item.day - 1) % 7 === 6;

            if (item.isOfficialHoliday) button.classList.add("is-holiday");
            else {
                const dot = document.createElement("span");
                dot.className = "birthday-calendar-event-dot";
                dot.setAttribute("aria-hidden", "true");
                button.appendChild(dot);
            }

            const labels = item.titles.join("؛ ");
            const details = (item.isOfficialHoliday ? "تعطیل رسمی؛ " : "") + labels;
            button.title = (isFriday ? "جمعه؛ " : "") + details;
            button.setAttribute("aria-label",
                button.getAttribute("aria-label") + " - " + details);

            const row = document.createElement("button");
            row.type = "button";
            row.className = "birthday-event-row";
            if (item.isOfficialHoliday) row.classList.add("is-holiday");
            if (isFriday) row.classList.add("is-friday");
            row.dataset.eventDay = String(item.day);
            row.setAttribute("aria-pressed", String(button.classList.contains("is-selected")));

            const date = document.createElement("span");
            date.className = "birthday-event-date";
            date.textContent = toFaNumber(item.day) + " " + persianMonths[month - 1];
            row.appendChild(date);

            const titles = document.createElement("span");
            titles.className = "birthday-event-titles";
            for (const value of item.titles) {
                const text = document.createElement("span");
                text.className = "birthday-event-title";
                text.textContent = value;
                titles.appendChild(text);
            }
            if (item.isOfficialHoliday || isFriday) {
                const tag = document.createElement("span");
                tag.className = "birthday-event-holiday-label";
                tag.textContent = item.isOfficialHoliday ? "تعطیل رسمی" : "جمعه";
                titles.appendChild(tag);
            }
            row.appendChild(titles);
            row.addEventListener("click", () => button.click());
            eventsList.appendChild(row);
        }
    }


    function renderCalendar() {

        const renderId = ++calendarRenderId;

        title.textContent =
            `${persianMonths[currentMonth - 1]} ${toFaNumber(currentYear)}`;


        grid.innerHTML = "";


        const firstGregorian =
            findGregorianDateForPersian(
                currentYear,
                currentMonth,
                1
            );


        const firstWeekDay =
            getSaturdayBasedWeekDay(
                firstGregorian
            );


        const daysInMonth =
            getPersianMonthDays(
                currentYear,
                currentMonth
            );


        // =====================================================
        // خانه‌های خالی قبل از روز اول ماه
        // =====================================================
        for (
            let i = 0;
            i < firstWeekDay;
            i++
        ) {

            const empty =
                document.createElement("div");


            empty.className =
                "birthday-calendar-empty";


            empty.setAttribute(
                "aria-hidden",
                "true"
            );


            grid.appendChild(empty);
        }


        // =====================================================
        // روزهای ماه
        // =====================================================
        for (
            let day = 1;
            day <= daysInMonth;
            day++
        ) {

            const dayBirthdays =
                getBirthdaysForDay(
                    currentMonth,
                    day
                );


            const todayFlag =
                isToday(
                    currentYear,
                    currentMonth,
                    day
                );


            const button =
                document.createElement("button");


            button.type = "button";

            button.dataset.calendarDay =
                String(day);


            button.className =
                "birthday-calendar-day";
            const isFriday = (firstWeekDay + day - 1) % 7 === 6;
            if (isFriday) button.classList.add("is-friday");
            button.setAttribute("aria-pressed", "false");


            // =================================================
            // امروز
            // =================================================
            if (todayFlag) {

                button.classList.add(
                    "is-today"
                );
            }


            // =================================================
            // تولد
            // =================================================
            if (dayBirthdays.length > 0) {

                button.classList.add(
                    "has-birthday"
                );
            }


            // =================================================
            // Accessibility
            // =================================================
            const ariaParts = [
                `${toFaNumber(day)} ${persianMonths[currentMonth - 1]} ${toFaNumber(currentYear)}`
            ];


            if (todayFlag) {
                ariaParts.push("امروز");
                button.setAttribute("aria-current", "date");
            }
            if (isFriday) ariaParts.push("جمعه، تعطیل هفتگی");


            if (dayBirthdays.length > 0) {

                ariaParts.push(
                    `${toFaNumber(dayBirthdays.length)} تولد`
                );
            }


            button.setAttribute(
                "aria-label",
                ariaParts.join(" - ")
            );


            // =================================================
            // Badge تعداد تولد
            // =================================================
            let badges = "";


            if (dayBirthdays.length > 0) {

                badges = `

                    <span class="birthday-calendar-badge">

                        ${toFaNumber(dayBirthdays.length)}

                    </span>
                `;
            }


            // =================================================
            // محتوای روز
            // =================================================
            button.innerHTML = `

                <span class="birthday-calendar-day-number">
                    ${toFaNumber(day)}
                </span>

                ${badges}
                ${todayFlag ? '<span class="birthday-calendar-today-dot" aria-hidden="true"></span>' : ""}
            `;


            // =================================================
            // کلیک روی روز
            // =================================================
            button.addEventListener(
                "click",
                function () {

                    selectDayButton(
                        button
                    );


                    showBirthdaysForDay(
                        currentYear,
                        currentMonth,
                        day
                    );
                }
            );


            grid.appendChild(button);
        }

        // پایان ردیف هفته، برای حفظ قاب منظم.
        const trailingCells = (7 - (firstWeekDay + daysInMonth) % 7) % 7;
        for (let i = 0; i < trailingCells; i++) {
            const empty = document.createElement("div");
            empty.className = "birthday-calendar-empty";
            empty.setAttribute("aria-hidden", "true");
            grid.appendChild(empty);
        }

        void updateCalendarEvents(currentYear, currentMonth, renderId, firstWeekDay);
    }


    // =========================================================
    // انتخاب امروز
    // =========================================================
    function selectToday() {

        if (
            Number(currentYear) !== Number(today.year) ||
            Number(currentMonth) !== Number(today.month)
        ) {
            return;
        }


        const todayButton =
            grid.querySelector(
                `[data-calendar-day="${today.day}"]`
            );


        if (!todayButton) {
            return;
        }


        selectDayButton(
            todayButton
        );


        showBirthdaysForDay(
            today.year,
            today.month,
            today.day
        );
    }


    // =========================================================
    // ماه قبل
    // =========================================================
    btnPrev?.addEventListener(
        "click",
        function () {

            currentMonth--;


            if (currentMonth < 1) {

                currentMonth = 12;
                currentYear--;
            }


            renderCalendar();

            resetSelectedDayPanel();
        }
    );


    // =========================================================
    // ماه بعد
    // =========================================================
    btnNext?.addEventListener(
        "click",
        function () {

            currentMonth++;


            if (currentMonth > 12) {

                currentMonth = 1;
                currentYear++;
            }


            renderCalendar();

            resetSelectedDayPanel();
        }
    );


    // =========================================================
    // امروز
    // =========================================================
    btnToday?.addEventListener(
        "click",
        function () {

            today = getTodayPersian();

            currentYear =
                today.year;

            currentMonth =
                today.month;


            renderCalendar();


            setTimeout(
                function () {

                    selectToday();

                },
                0
            );
        }
    );


    // =========================================================
    // اجرای اولیه
    // =========================================================
    renderCalendar();


    // =========================================================
    // در شروع امروز را انتخاب کن
    // =========================================================
    setTimeout(
        function () {

            selectToday();

        },
        0
    );

})();
//(function () {
//    "use strict";

//    // =========================================================
//    // Elements
//    // =========================================================
//    const grid = document.getElementById("birthdayCalendarGrid");
//    const title = document.getElementById("birthdayCalendarTitle");

//    const btnPrev = document.getElementById("birthdayCalendarPrev");
//    const btnNext = document.getElementById("birthdayCalendarNext");
//    const btnToday = document.getElementById("birthdayCalendarToday");

//    const selectedDateEl = document.getElementById("birthdaySelectedDate");
//    const studentListEl = document.getElementById("birthdayStudentList");
//    const birthdayCountEl = document.getElementById("birthdayCount");

//    const dataElement = document.getElementById("studentBirthdaysData");

//    if (!grid || !title || !dataElement) {
//        return;
//    }


//    // =========================================================
//    // دریافت اطلاعات دانش‌آموزان
//    // =========================================================
//    let birthdays = [];

//    try {
//        birthdays = JSON.parse(dataElement.textContent || "[]");
//    } catch (error) {
//        console.error("Birthday data parse error:", error);
//        birthdays = [];
//    }


//    // =========================================================
//    // نام ماه‌های شمسی
//    // =========================================================
//    const persianMonths = [
//        "فروردین",
//        "اردیبهشت",
//        "خرداد",
//        "تیر",
//        "مرداد",
//        "شهریور",
//        "مهر",
//        "آبان",
//        "آذر",
//        "دی",
//        "بهمن",
//        "اسفند"
//    ];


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
//    // دریافت تاریخ شمسی امروز با Intl
//    // =========================================================
//    function getTodayPersian() {

//        const formatter = new Intl.DateTimeFormat(
//            "en-US-u-ca-persian",
//            {
//                year: "numeric",
//                month: "numeric",
//                day: "numeric"
//            }
//        );

//        const parts =
//            formatter.formatToParts(new Date());

//        let year = 0;
//        let month = 0;
//        let day = 0;

//        parts.forEach(part => {

//            if (part.type === "year") {
//                year = parseInt(part.value, 10);
//            }

//            if (part.type === "month") {
//                month = parseInt(part.value, 10);
//            }

//            if (part.type === "day") {
//                day = parseInt(part.value, 10);
//            }

//        });

//        return {
//            year,
//            month,
//            day
//        };
//    }


//    const today = getTodayPersian();

//    let currentYear = today.year;
//    let currentMonth = today.month;


//    // =========================================================
//    // تبدیل تاریخ شمسی به میلادی
//    // =========================================================
//    function findGregorianDateForPersian(pYear, pMonth, pDay) {

//        const approximateYear =
//            pYear + 621;

//        const start = new Date(
//            approximateYear,
//            Math.max(0, pMonth - 2),
//            1
//        );


//        for (let i = 0; i < 100; i++) {

//            const candidate =
//                new Date(start);

//            candidate.setDate(
//                start.getDate() + i
//            );


//            const formatter =
//                new Intl.DateTimeFormat(
//                    "en-US-u-ca-persian",
//                    {
//                        year: "numeric",
//                        month: "numeric",
//                        day: "numeric"
//                    }
//                );


//            const parts =
//                formatter.formatToParts(candidate);


//            let y = 0;
//            let m = 0;
//            let d = 0;


//            parts.forEach(part => {

//                if (part.type === "year") {
//                    y = parseInt(part.value, 10);
//                }

//                if (part.type === "month") {
//                    m = parseInt(part.value, 10);
//                }

//                if (part.type === "day") {
//                    d = parseInt(part.value, 10);
//                }

//            });


//            if (
//                y === pYear &&
//                m === pMonth &&
//                d === pDay
//            ) {
//                return candidate;
//            }

//        }


//        return null;
//    }


//    // =========================================================
//    // تعداد روزهای ماه شمسی
//    // =========================================================
//    function getPersianMonthDays(year, month) {

//        if (month >= 1 && month <= 6) {
//            return 31;
//        }


//        if (month >= 7 && month <= 11) {
//            return 30;
//        }


//        // اسفند
//        const firstEsfand =
//            findGregorianDateForPersian(
//                year,
//                12,
//                1
//            );


//        const firstNextYear =
//            findGregorianDateForPersian(
//                year + 1,
//                1,
//                1
//            );


//        if (!firstEsfand || !firstNextYear) {
//            return 29;
//        }


//        const diff =
//            Math.round(
//                (firstNextYear - firstEsfand) /
//                (1000 * 60 * 60 * 24)
//            );


//        return diff;
//    }


//    // =========================================================
//    // index روز هفته
//    //
//    // JS:
//    // Sunday = 0
//    // Monday = 1
//    // ...
//    // Saturday = 6
//    //
//    // تقویم:
//    // Saturday = 0
//    // Sunday   = 1
//    // ...
//    // Friday   = 6
//    // =========================================================
//    function getSaturdayBasedWeekDay(date) {

//        if (!date) {
//            return 0;
//        }


//        const jsDay =
//            date.getDay();


//        return (jsDay + 1) % 7;
//    }


//    // =========================================================
//    // دانش‌آموزان متولد یک روز مشخص
//    // =========================================================
//    function getBirthdaysForDay(month, day) {

//        return birthdays.filter(student =>

//            Number(student.birthMonth) === Number(month) &&
//            Number(student.birthDay) === Number(day)

//        );
//    }


//    // =========================================================
//    // آیا امروز است؟
//    // =========================================================
//    function isToday(year, month, day) {

//        return (
//            Number(year) === Number(today.year) &&
//            Number(month) === Number(today.month) &&
//            Number(day) === Number(today.day)
//        );
//    }


//    // =========================================================
//    // نام روز هفته
//    // =========================================================
//    function getPersianWeekDay(year, month, day) {

//        const date =
//            findGregorianDateForPersian(
//                year,
//                month,
//                day
//            );


//        if (!date) {
//            return "";
//        }


//        return new Intl.DateTimeFormat(
//            "fa-IR",
//            {
//                weekday: "long"
//            }
//        ).format(date);
//    }


//    // =========================================================
//    // Reset اطلاعات روز انتخاب شده
//    // =========================================================
//    function resetSelectedDayPanel() {

//        if (selectedDateEl) {

//            selectedDateEl.textContent =
//                "یک روز از تقویم را انتخاب کنید.";
//        }


//        if (birthdayCountEl) {

//            birthdayCountEl.textContent = "";

//            birthdayCountEl.classList.add("hidden");
//            birthdayCountEl.classList.remove("flex");
//        }


//        if (studentListEl) {

//            studentListEl.innerHTML = `

//                <div class="flex flex-col items-center justify-center
//                            text-center py-10">

//                    <div class="w-12 h-12 rounded-full bg-slate-100
//                                flex items-center justify-center
//                                text-xl mb-3">
//                        🎂
//                    </div>

//                    <p class="text-sm font-bold text-slate-600">
//                        روز مورد نظر را انتخاب کنید
//                    </p>

//                    <p class="text-xs text-slate-400 mt-1">
//                        تولد دانش‌آموزان این قسمت نمایش داده می‌شود.
//                    </p>

//                </div>
//            `;
//        }
//    }


//    // =========================================================
//    // نمایش دانش‌آموزان یک روز
//    // =========================================================
//    function showBirthdaysForDay(year, month, day) {

//        const items =
//            getBirthdaysForDay(
//                month,
//                day
//            );


//        const weekDay =
//            getPersianWeekDay(
//                year,
//                month,
//                day
//            );


//        if (selectedDateEl) {

//            selectedDateEl.textContent =
//                `${weekDay} ${toFaNumber(day)} ${persianMonths[month - 1]} ${toFaNumber(year)}`;
//        }


//        // =====================================================
//        // تعداد تولد
//        // =====================================================
//        if (birthdayCountEl) {

//            if (items.length > 0) {

//                birthdayCountEl.textContent =
//                    `${toFaNumber(items.length)} مورد`;

//                birthdayCountEl.classList.remove("hidden");
//                birthdayCountEl.classList.add("flex");

//            } else {

//                birthdayCountEl.textContent = "";

//                birthdayCountEl.classList.add("hidden");
//                birthdayCountEl.classList.remove("flex");
//            }

//        }


//        if (!studentListEl) {
//            return;
//        }


//        // =====================================================
//        // اگر تولدی وجود ندارد
//        // =====================================================
//        if (!items.length) {

//            studentListEl.innerHTML = `

//                <div class="flex flex-col items-center justify-center
//                            text-center py-10">

//                    <div class="w-12 h-12 rounded-full bg-slate-100
//                                flex items-center justify-center
//                                text-xl mb-3">
//                        🎂
//                    </div>

//                    <p class="text-sm font-bold text-slate-600">
//                        تولدی در این روز ثبت نشده است.
//                    </p>

//                    <p class="text-xs text-slate-400 mt-1">
//                        دانش‌آموزی با تاریخ تولد این روز یافت نشد.
//                    </p>

//                </div>
//            `;

//            return;
//        }


//        // =====================================================
//        // کارت دانش‌آموزان
//        // =====================================================
//        studentListEl.innerHTML =
//            items.map(student => {

//                const photo =
//                    student.photo ||
//                    "/uploads/students/default.png";


//                const fullName =
//                    escapeHtml(
//                        student.fullName ||
//                        `${student.firstName || ""} ${student.lastName || ""}`
//                    );


//                const age =
//                    student.age !== null &&
//                        student.age !== undefined
//                        ? toFaNumber(student.age)
//                        : "—";


//                const birthDate =
//                    student.birthDateShamsi
//                        ? toFaNumber(student.birthDateShamsi)
//                        : "ثبت نشده";


//                return `

//                    <div class="birthday-student-card">

//                        <div class="birthday-student-card-inner">

//                            <img
//                                src="${escapeHtml(photo)}"
//                                alt="${fullName}"
//                                class="birthday-student-photo"
//                                loading="lazy"
//                                onerror="this.onerror=null;this.src='/uploads/students/default.png';"
//                            />


//                            <div class="birthday-student-info">

//                                <div class="birthday-student-name">
//                                    ${fullName}
//                                </div>


//                                <div class="birthday-student-meta">

//                                    <span class="birthday-student-badge">
//                                        تولد مبارک
//                                    </span>


//                                    <span class="birthday-student-age">
//                                        ${age} سالگی
//                                    </span>

//                                </div>


//                                <div class="birthday-student-date">

//                                    تاریخ تولد:
//                                    ${birthDate}

//                                </div>

//                            </div>

//                        </div>

//                    </div>
//                `;

//            }).join("");
//    }


//    // =========================================================
//    // انتخاب ظاهری روز
//    // =========================================================
//    function selectDayButton(button) {

//        grid
//            .querySelectorAll("[data-calendar-day]")
//            .forEach(item => {

//                item.classList.remove(
//                    "is-selected"
//                );

//            });


//        if (button) {

//            button.classList.add(
//                "is-selected"
//            );
//        }
//    }


//    // =========================================================
//    // Render Calendar
//    // =========================================================
//    function renderCalendar() {

//        title.textContent =
//            `${persianMonths[currentMonth - 1]} ${toFaNumber(currentYear)}`;


//        grid.innerHTML = "";


//        const firstGregorian =
//            findGregorianDateForPersian(
//                currentYear,
//                currentMonth,
//                1
//            );


//        const firstWeekDay =
//            getSaturdayBasedWeekDay(
//                firstGregorian
//            );


//        const daysInMonth =
//            getPersianMonthDays(
//                currentYear,
//                currentMonth
//            );


//        // =====================================================
//        // خانه‌های خالی قبل از روز اول ماه
//        // =====================================================
//        for (
//            let i = 0;
//            i < firstWeekDay;
//            i++
//        ) {

//            const empty =
//                document.createElement("div");


//            empty.className =
//                "birthday-calendar-empty";


//            empty.setAttribute(
//                "aria-hidden",
//                "true"
//            );


//            grid.appendChild(empty);
//        }


//        // =====================================================
//        // روزهای ماه
//        // =====================================================
//        for (
//            let day = 1;
//            day <= daysInMonth;
//            day++
//        ) {

//            const dayBirthdays =
//                getBirthdaysForDay(
//                    currentMonth,
//                    day
//                );


//            const todayFlag =
//                isToday(
//                    currentYear,
//                    currentMonth,
//                    day
//                );


//            const button =
//                document.createElement("button");


//            button.type = "button";

//            button.dataset.calendarDay =
//                String(day);


//            button.className =
//                "birthday-calendar-day";


//            // =================================================
//            // امروز
//            // =================================================
//            if (todayFlag) {

//                button.classList.add(
//                    "is-today"
//                );
//            }


//            // =================================================
//            // تولد
//            // =================================================
//            if (dayBirthdays.length > 0) {

//                button.classList.add(
//                    "has-birthday"
//                );
//            }


//            // =================================================
//            // Accessibility
//            // =================================================
//            const ariaParts = [
//                `${toFaNumber(day)} ${persianMonths[currentMonth - 1]} ${toFaNumber(currentYear)}`
//            ];


//            if (todayFlag) {
//                ariaParts.push("امروز");
//            }


//            if (dayBirthdays.length > 0) {

//                ariaParts.push(
//                    `${toFaNumber(dayBirthdays.length)} تولد`
//                );
//            }


//            button.setAttribute(
//                "aria-label",
//                ariaParts.join(" - ")
//            );


//            // =================================================
//            // Badge تعداد تولد
//            // =================================================
//            let badges = "";


//            if (dayBirthdays.length > 0) {

//                badges = `

//                    <span class="birthday-calendar-badge">

//                        ${toFaNumber(dayBirthdays.length)}

//                    </span>
//                `;
//            }


//            // =================================================
//            // محتوای روز
//            // =================================================
//            button.innerHTML = `

//                <span class="birthday-calendar-day-number">
//                    ${toFaNumber(day)}
//                </span>

//                ${badges}
//            `;


//            // =================================================
//            // کلیک روی روز
//            // =================================================
//            button.addEventListener(
//                "click",
//                function () {

//                    selectDayButton(
//                        button
//                    );


//                    showBirthdaysForDay(
//                        currentYear,
//                        currentMonth,
//                        day
//                    );
//                }
//            );


//            grid.appendChild(button);
//        }
//    }


//    // =========================================================
//    // انتخاب امروز
//    // =========================================================
//    function selectToday() {

//        if (
//            Number(currentYear) !== Number(today.year) ||
//            Number(currentMonth) !== Number(today.month)
//        ) {
//            return;
//        }


//        const todayButton =
//            grid.querySelector(
//                `[data-calendar-day="${today.day}"]`
//            );


//        if (!todayButton) {
//            return;
//        }


//        selectDayButton(
//            todayButton
//        );


//        showBirthdaysForDay(
//            today.year,
//            today.month,
//            today.day
//        );
//    }


//    // =========================================================
//    // ماه قبل
//    // =========================================================
//    btnPrev?.addEventListener(
//        "click",
//        function () {

//            currentMonth--;


//            if (currentMonth < 1) {

//                currentMonth = 12;
//                currentYear--;
//            }


//            renderCalendar();

//            resetSelectedDayPanel();
//        }
//    );


//    // =========================================================
//    // ماه بعد
//    // =========================================================
//    btnNext?.addEventListener(
//        "click",
//        function () {

//            currentMonth++;


//            if (currentMonth > 12) {

//                currentMonth = 1;
//                currentYear++;
//            }


//            renderCalendar();

//            resetSelectedDayPanel();
//        }
//    );


//    // =========================================================
//    // امروز
//    // =========================================================
//    btnToday?.addEventListener(
//        "click",
//        function () {

//            currentYear =
//                today.year;

//            currentMonth =
//                today.month;


//            renderCalendar();


//            setTimeout(
//                function () {

//                    selectToday();

//                },
//                0
//            );
//        }
//    );


//    // =========================================================
//    // اجرای اولیه
//    // =========================================================
//    renderCalendar();


//    // =========================================================
//    // در شروع امروز را انتخاب کن
//    // =========================================================
//    setTimeout(
//        function () {

//            selectToday();

//        },
//        0
//    );

//})();