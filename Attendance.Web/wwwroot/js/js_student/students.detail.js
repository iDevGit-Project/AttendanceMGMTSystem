//(function () {
//    // ---------------------------
//    // Helpers
//    // ---------------------------
//    function hasSwal() {
//        return typeof window.Swal !== "undefined" && typeof window.Swal.fire === "function";
//    }

//    function faToEn(input) {
//        return (input || "")
//            .replace(/۰/g, "0").replace(/۱/g, "1").replace(/۲/g, "2").replace(/۳/g, "3").replace(/۴/g, "4")
//            .replace(/۵/g, "5").replace(/۶/g, "6").replace(/۷/g, "7").replace(/۸/g, "8").replace(/۹/g, "9");
//    }

//    function cleanNationalCode(v) {
//        v = faToEn(v);
//        v = (v || "").replace(/\D/g, "");
//        return v;
//    }

//    function nowShamsiDateTime() {
//        // تاریخ/ساعت شمسی لحظه‌ای
//        return new Date().toLocaleString("fa-IR");
//    }

//    function sleep(ms) {
//        return new Promise(r => setTimeout(r, ms));
//    }

//    async function fetchReportDataByNationalCode(nationalCode) {
//        const url = `/Students/ReportDataByNationalCode?nationalCode=${encodeURIComponent(nationalCode)}`;

//        const res = await fetch(url, {
//            method: "GET",
//            headers: { "Accept": "application/json" }
//        });

//        if (!res.ok) {
//            let msg = `خطا در دریافت اطلاعات (کد: ${res.status})`;
//            try {
//                const j = await res.json();
//                if (j && j.message) msg = j.message;
//            } catch (_) { }
//            throw new Error(msg);
//        }

//        const data = await res.json();
//        if (!data || data.ok === false) {
//            throw new Error((data && data.message) || "خطا در دریافت اطلاعات گزارش");
//        }
//        return data;
//    }

//    // ---------------------------
//    // Report Builder (Same style as Details Report)
//    // ---------------------------
//    function buildReportHtml(data) {
//        // endpoint شما معمولاً { ok:true, payload:{...} } برمی‌گرداند
//        const p = data.payload || data;

//        // پشتیبانی از ساختارهای مختلف خروجی
//        const student = p.student || p;

//        const forms = p.forms || student.forms || [];
//        const formsRows = (forms || [])
//            .map(f => `<tr><td>${(f.label ?? "").toString()}</td><td>${(f.value ?? "").toString()}</td></tr>`)
//            .join("");

//        function row(label, val) {
//            const v = (val === null || val === undefined || val === "") ? "ثبت نشده" : String(val);
//            return `<tr><td class="lbl">${label}</td><td class="val">${v}</td></tr>`;
//        }

//        const generatedAt = nowShamsiDateTime();

//        const fullName =
//            student.fullName ??
//            (student.firstName ? (student.firstName + " " + (student.lastName ?? "")) : "—");

//        const photoSrc = student.photoSrc || student.photo || student.photoPath || "";

//        return `
//<!doctype html>
//<html lang="fa" dir="rtl">
//<head>
//<meta charset="utf-8"/>
//<meta name="viewport" content="width=device-width,initial-scale=1"/>
//<title>گزارش دانش‌آموز</title>
//<style>
//      @font-face {
//        font-family: 'IRANSans';
//        src: url('/fonts/IRANSansWeb_Light.woff2') format('truetype');
//    }
//  @page { size: A4; margin: 12mm; }
//  body { font-family: IRANSans; color:#0f172a; margin:0; }
//  .wrap { padding: 12px; }
//  .head { display:flex; justify-content:space-between; align-items:flex-start; gap:12px; border:1px solid #e2e8f0; border-radius:12px; padding:12px; }
//  .title { font-size:14px; font-weight:800; }
//  .meta { font-size:14px; color:#64748b; margin-top:6px; }
//  .badge { display:inline-block; padding:4px 10px; border-radius:999px; background:#bfdbfe; font-weight:800; font-size:14px; }
//  .photo { width:90px; height:90px; border-radius:12px; border:1px solid #e2e8f0; object-fit:cover; }
//  h3 { margin:14px 0 8px; font-size:14px; font-weight:900; background:#f1f5f9; padding:6px 10px; border-radius:10px; color:#94a3b8; text-align:center; }
//  table { width:100%; border-collapse:collapse; }
//  td { border:1px solid #e2e8f0; padding:8px; font-size:14px; vertical-align:top; }
//  td.lbl { width:34%; background:#f8fafc; font-weight:800; color:#334155; }
//  td.val { font-weight:700; }

//  /* دکمه‌ها در چاپ/PDF مخفی شوند */
//  @media print { .no-print { display:none !important; } }

//  .footer { margin-top:14px; text-align:center; color:#64748b; font-size:12px; }
//</style>
//</head>
//<body>
//<div class="wrap">
//  <div class="head">
//    <div>
//      <div class="title">گزارش کامل دانش‌آموز</div>
//      <div class="meta">نام و نام خانوادگی: <span class="badge">${fullName}</span></div>
//    </div>
//    ${photoSrc ? `<img class="photo" src="${photoSrc}" />` : ""}
//  </div>

//  <h3>اطلاعات دانش‌آموز در سیستم</h3>
//  <table>
//    ${row("وضعیت دانش‌آموز", student.status)}
//    ${row("تاریخ تولد (شمسی)", student.birthDateShamsi || student.birthDate)}
//    ${row("تاریخ ورود به طرح (شمسی)", student.entryDateShamsi || student.entryDate)}
//    ${row("پایه تحصیلی", student.grade)}
//    ${row("نام مدرسه", student.schoolName || student.school)}
//    ${row("نام مربی", student.coachName || student.coach)}
//    ${row("کد ملی", student.nationalCode)}
//    ${row("علت غیرفعال‌سازی", student.inactiveReason)}
//  </table>

//  <h3>وضعیت شهریه و پرداخت</h3>
//  <table>
//    ${row("وضعیت پرداخت شهریه", student.paymentStatusText || student.paymentStatus)}
//    ${row("شهریه مصوب شش‌ماهه", student.approvedSixMonthTuitionText || student.approvedSixMonthTuition)}
//    ${row("مبلغ پرداختی تا کنون", student.paidAmountSoFarText || student.paidAmountSoFar)}
//  </table>

//  <h3>اطلاعات تکمیلی</h3>
//  <table>
//    ${row("وضعیت تملک", student.ownershipStatusText || student.ownershipStatus)}
//    ${row("شماره دانش‌آموز", student.studentPhone)}
//    ${row("شماره پدر", student.fatherPhone)}
//    ${row("شماره مادر", student.motherPhone)}
//    ${row("شغل پدر", student.fatherJob)}
//    ${row("شغل مادر", student.motherJob)}
//    ${row("آخرین معدل (عددی)", student.lastAverageScore)}
//    ${row("آخرین معدل (توضیح)", student.lastAverageDescription)}
//    ${row("آدرس منزل", student.homeAddress || student.address)}
//  </table>

//  <h3>عضویت در شبکه اجتماعی</h3>
//  <table>
//    ${row("وضعیت عضویت والدین در ایتا", student.isParentInEitaaText || student.isParentInEitaa)}
//  </table>

//  <h3>وضعیت فرم‌ها</h3>
//  <table>
//    <tr><td class="lbl">عنوان فرم</td><td class="val">وضعیت</td></tr>
//    ${formsRows || "<tr><td colspan='2'>اطلاعاتی موجود نیست</td></tr>"}
//  </table>

//  <!-- تاریخ/ساعت چاپ، وسط پایین -->
//  <div class="footer">تاریخ و ساعت چاپ: ${generatedAt}</div>

//  <div class="no-print" style="margin-top:12px; display:flex; gap:8px; justify-content:center;">
//    <button onclick="window.print()" style="padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">دریافت خروجی اطلاعات</button>
//    <button onclick="window.close()" style="padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">توقف و بازگشت</button>
//  </div>
//</div>

//<script>
//  // علاوه بر CSS، به محض شروع چاپ هم مخفی شود (برای مرورگرهایی که با CSS مشکل دارند)
//  (function(){
//    const hideNoPrint = () => {
//      document.querySelectorAll('.no-print').forEach(x => x.style.display = 'none');
//    };
//    const showNoPrint = () => {
//      document.querySelectorAll('.no-print').forEach(x => x.style.display = '');
//    };
//    window.addEventListener('beforeprint', hideNoPrint);
//    window.addEventListener('afterprint', showNoPrint);
//  })();
//<\/script>

//</body>
//</html>`;
//    }

//    function openReportWindow(html) {
//        const w = window.open("", "_blank");
//        if (!w) {
//            if (hasSwal()) Swal.fire({ icon: "error", title: "خطا", text: "Popup بلاک شده. اجازه باز شدن پنجره جدید را بده." });
//            else alert("Popup بلاک شده. اجازه باز شدن پنجره جدید را بده.");
//            return;
//        }
//        w.document.open();
//        w.document.write(html);
//        w.document.close();
//    }

//    // ---------------------------
//    // Main UI (Swal on Index)
//    // ---------------------------
//    window.openStudentsReportSwal = async function () {
//        if (!hasSwal()) {
//            alert("SweetAlert2 لود نشده است. لطفاً اسکریپت Swal را در Index اضافه کن.");
//            return;
//        }

//        const { value: choice } = await Swal.fire({
//            title: "گزارش دانش‌آموزان",
//            text: "نوع گزارش را انتخاب کنید:",
//            icon: "info",
//            showCancelButton: true,
//            confirmButtonText: "ادامه",
//            cancelButtonText: "انصراف",
//            input: "radio",
//            inputOptions: {
//                all: "گزارش کلی از دانش‌آموزان",
//                national: "گزارش بر اساس کد ملی دانش‌آموز"
//            },
//            inputValidator: (v) => (!v ? "یکی از گزینه‌ها را انتخاب کنید." : null)
//        });

//        if (!choice) return;

//        if (choice === "all") {
//            Swal.fire({
//                icon: "info",
//                title: "فعلاً غیرفعال",
//                text: "در این مرحله فقط گزارش بر اساس کد ملی فعال است."
//            });
//            return;
//        }

//        const { value: nationalCodeRaw } = await Swal.fire({
//            title: "گزارش بر اساس کد ملی",
//            input: "text",
//            inputLabel: "کد ملی دانش‌آموز را وارد کنید",
//            inputPlaceholder: "مثلاً 1234567890",
//            showCancelButton: true,
//            confirmButtonText: "ساخت گزارش",
//            cancelButtonText: "انصراف",
//            inputAttributes: {
//                inputmode: "numeric",
//                maxlength: "10",
//                autocapitalize: "off",
//                autocorrect: "off"
//            },
//            preConfirm: (v) => {
//                const nc = cleanNationalCode(v);
//                if (!nc) {
//                    Swal.showValidationMessage("کد ملی را وارد کنید.");
//                    return false;
//                }
//                if (nc.length !== 10) {
//                    Swal.showValidationMessage("کد ملی باید ۱۰ رقم باشد.");
//                    return false;
//                }
//                return nc;
//            }
//        });

//        if (!nationalCodeRaw) return;
//        const nationalCode = cleanNationalCode(nationalCodeRaw);

//        // Loading (چند ثانیه)
//        Swal.fire({
//            title: "در حال ساخت گزارش...",
//            html: "لطفاً چند لحظه صبر کنید",
//            allowOutsideClick: false,
//            allowEscapeKey: false,
//            didOpen: async () => {
//                Swal.showLoading();
//                try {
//                    // حس حرفه‌ای (اختیاری)
//                    await sleep(1200);

//                    const data = await fetchReportDataByNationalCode(nationalCode);
//                    const html = buildReportHtml(data);
//                    openReportWindow(html);

//                    Swal.close();
//                } catch (e) {
//                    Swal.fire({ icon: "error", title: "خطا", text: e.message || "خطا در تولید گزارش" });
//                }
//            }
//        });
//    };

//    // ---------------------------
//    // Bind button on Index (NO onclick needed)
//    // ---------------------------
//    document.addEventListener("DOMContentLoaded", function () {
//        const btn = document.getElementById("btnReports");
//        if (!btn) return;

//        btn.addEventListener("click", function () {
//            window.openStudentsReportSwal();
//        });
//    });

//})();

//=====================================================================================================================
(function () {
    // ---------------------------
    // Helpers (Common)
    // ---------------------------
    function hasSwal() {
        return typeof window.Swal !== "undefined" && typeof window.Swal.fire === "function";
    }

    function faToEn(input) {
        return (input || "")
            .replace(/۰/g, "0").replace(/۱/g, "1").replace(/۲/g, "2").replace(/۳/g, "3").replace(/۴/g, "4")
            .replace(/۵/g, "5").replace(/۶/g, "6").replace(/۷/g, "7").replace(/۸/g, "8").replace(/۹/g, "9");
    }

    function cleanNationalCode(v) {
        v = faToEn(v);
        v = (v || "").replace(/\D/g, "");
        return v;
    }

    function nowShamsiDateTime() {
        return new Date().toLocaleString("fa-IR");
    }

    function sleep(ms) {
        return new Promise(r => setTimeout(r, ms));
    }

    function makeAbsoluteUrl(url) {
        if (!url) return "";
        url = String(url).trim();
        if (!url) return "";
        if (url.startsWith("http://") || url.startsWith("https://") || url.startsWith("data:")) return url;
        if (url.startsWith("//")) return window.location.protocol + url;
        if (url.startsWith("/")) return window.location.origin + url;
        // relative path
        return window.location.origin + "/" + url.replace(/^\.?\//, "");
    }

    function valueOrNotSet(v) {
        return (v === null || v === undefined || String(v).trim() === "") ? "ثبت نشده" : String(v);
    }

    // ---------------------------
    // 1) DETAILS PAGE: DOM Scraper (روش مطمئن شما)
    // ---------------------------
    function normText(s) {
        return (s || "")
            .replace(/\s+/g, " ")
            .replace(/[:：]\s*$/, "")
            .trim();
    }

    function findValueByLabel(labelText) {
        const ps = Array.from(document.querySelectorAll("p"));
        for (const p of ps) {
            const t = normText(p.textContent);
            if (t.startsWith(labelText)) {
                const spans = Array.from(p.querySelectorAll("span"));
                if (spans.length) {
                    const last = spans[spans.length - 1];
                    const v = normText(last.textContent);
                    if (v) return v;
                }
                const idx = t.indexOf(":");
                if (idx >= 0) return normText(t.slice(idx + 1));
                return t;
            }
        }
        return "ثبت نشده";
    }

    function getStatusActive() {
        const green = document.querySelector("span.bg-green-100");
        const rose = document.querySelector("span.bg-rose-100");
        const tg = green ? normText(green.textContent) : "";
        const tr = rose ? normText(rose.textContent) : "";
        if (tg === "فعال") return "فعال";
        if (tr === "غیرفعال") return "غیرفعال";
        return findValueByLabel("وضعیت دانش آموز در سیستم");
    }

    function getEitaaMembership() {
        const fullText = normText(document.body.innerText);
        if (fullText.includes("عضو هستند")) return "عضو هستند";
        if (fullText.includes("عضو نیستند")) return "عضو نیستند";
        return "ثبت نشده";
    }

    function getFormsStatusFromDetailsDom() {
        return [
            { label: "فرم تعهدنامه", value: findValueByLabel("فرم تعهدنامه") },
            { label: "فرم مصاحبه دانش‌آموز", value: findValueByLabel("فرم مصاحبه دانش‌آموز") },
            { label: "فرم مصاحبه والدین", value: findValueByLabel("فرم مصاحبه والدین") },
            { label: "آزمون استعدادیابی", value: findValueByLabel("آزمون استعدادیابی") },
            { label: "فرم روانشناسی", value: findValueByLabel("فرم روانشناسی") },
            { label: "آزمون هوش", value: findValueByLabel("آزمون هوش") },
            { label: "آزمون وارک", value: findValueByLabel("آزمون وارک") }
        ];
    }

    function safeMoneyFromLabel(label) {
        const v = findValueByLabel(label);
        return v && v !== "ثبت نشده" ? v : "ثبت نشده";
    }

    function collectReportDataFromDetailsDom() {
        const name = normText(
            (document.querySelector("h2 span.bg-blue-200, h2 span.bg-blue-100, h2 span.bg-amber-300") || {}).textContent
        ) || (findValueByLabel("نام و نام خانوادگی") || "—");

        const img = document.querySelector("img[alt*='عکس'], img[alt*='student'], img.h-24.w-24, img.object-cover");
        const photoSrcRaw = img ? img.getAttribute("src") : "";
        const photoSrc = makeAbsoluteUrl(photoSrcRaw);

        return {
            generatedAt: nowShamsiDateTime(),
            student: {
                fullName: name,
                status: getStatusActive(),
                birthDateShamsi: findValueByLabel("تاریخ تولد"),
                entryDateShamsi: findValueByLabel("تاریخ ورود به طرح"),
                grade: findValueByLabel("پایه تحصیلی"),
                schoolName: findValueByLabel("نام مدرسه"),
                coachName: findValueByLabel("نام مربی"),
                nationalCode: findValueByLabel("کد ملی"),
                inactiveReason: findValueByLabel("علت غیرفعال‌سازی")
            },
            tuition: {
                paymentStatusText: findValueByLabel("وضعیت پرداخت شهریه"),
                approvedSixMonthTuitionText: safeMoneyFromLabel("شهریه مصوبه شش‌ماهه"),
                paidAmountSoFarText: safeMoneyFromLabel("هزینه پرداختی تا کنون")
            },
            extra: {
                ownershipStatusText: findValueByLabel("وضعیت تملک"),
                studentPhone: findValueByLabel("شماره دانش آموز"),
                fatherPhone: findValueByLabel("شماره پدر دانش آموز"),
                motherPhone: findValueByLabel("شماره مادر دانش آموز"),
                fatherJob: findValueByLabel("شغل پدر"),
                motherJob: findValueByLabel("شغل مادر"),
                lastAverageDescription: findValueByLabel("آخرین معدل (توضیح متنی)"),
                lastAverageScore: findValueByLabel("آخرین معدل (عددی)"),
                homeAddress: findValueByLabel("آدرس منزل")
            },
            social: {
                isParentInEitaaText: getEitaaMembership()
            },
            forms: getFormsStatusFromDetailsDom(),
            photoSrc
        };
    }

    // ---------------------------
    // 2) INDEX PAGE: Server JSON -> Normalize
    // ---------------------------
    async function fetchReportDataByNationalCode(nationalCode) {
        const url = `/Students/ReportDataByNationalCode?nationalCode=${encodeURIComponent(nationalCode)}`;
        const res = await fetch(url, { method: "GET", headers: { "Accept": "application/json" } });

        if (!res.ok) {
            let msg = `خطا در دریافت اطلاعات (کد: ${res.status})`;
            try {
                const j = await res.json();
                if (j && j.message) msg = j.message;
            } catch (_) { }
            throw new Error(msg);
        }

        const data = await res.json();
        if (!data || data.ok === false) {
            throw new Error((data && data.message) || "خطا در دریافت اطلاعات گزارش");
        }
        return data;
    }

    // نرمال‌سازی چند اسم مختلف (برای اینکه "ثبت نشده" نگیری)
    function normalizePayload(raw) {
        const p = raw.payload || raw;

        // بعضی endpoint ها student را داخل payload می‌گذارند، بعضی مستقیم
        const s = p.student || p;

        // forms ممکن است payload.forms باشد یا student.forms یا اصلاً نباشد
        const forms = p.forms || s.forms || [];

        // فیلدها با نام‌های مختلف
        const normalized = {
            generatedAt: nowShamsiDateTime(),
            student: {
                fullName: s.fullName || (s.firstName ? (s.firstName + " " + (s.lastName || "")) : ""),
                status: s.status || s.isActiveText || s.isActive, // اگر متن باشد
                birthDateShamsi: s.birthDateShamsi || s.birthDate || p.birthDateShamsi || "",
                entryDateShamsi: s.entryDateShamsi || s.entryDate || p.entryDateShamsi || "",
                grade: s.grade || "",
                schoolName: s.schoolName || s.school || "",
                coachName: s.coachName || s.coach || "",
                nationalCode: s.nationalCode || "",
                inactiveReason: s.inactiveReason || ""
            },
            tuition: {
                paymentStatusText: s.paymentStatusText || s.paymentStatus || "",
                approvedSixMonthTuitionText: s.approvedSixMonthTuitionText || s.approvedSixMonthTuition || "",
                paidAmountSoFarText: s.paidAmountSoFarText || s.paidAmountSoFar || ""
            },
            extra: {
                ownershipStatusText: s.ownershipStatusText || s.ownershipStatus || "",
                studentPhone: s.studentPhone || "",
                fatherPhone: s.fatherPhone || "",
                motherPhone: s.motherPhone || "",
                fatherJob: s.fatherJob || "",
                motherJob: s.motherJob || "",
                lastAverageScore: s.lastAverageScore || "",
                lastAverageDescription: s.lastAverageDescription || "",
                homeAddress: s.homeAddress || s.address || ""
            },
            social: {
                isParentInEitaaText: s.isParentInEitaaText || s.isParentInEitaa || ""
            },
            forms: (forms || []).map(f => ({
                label: f.label || f.title || "",
                value: f.value || f.statusText || f.status || ""
            })),
            photoSrc: makeAbsoluteUrl(s.photoSrc || s.photo || s.photoPath || p.photo || "")
        };

        return normalized;
    }

    // ---------------------------
    // Report Builder (Unified)
    // ---------------------------
    function buildReportHtml(normalizedData) {
        const data = normalizedData || {};
        const forms = data.forms || [];
        const formsRows = forms.length
            ? forms.map(f => `<tr><td>${valueOrNotSet(f.label)}</td><td>${valueOrNotSet(f.value)}</td></tr>`).join("")
            : "<tr><td colspan='2'>اطلاعاتی موجود نیست</td></tr>";

        function row(label, val) {
            return `<tr><td class="lbl">${label}</td><td class="val">${valueOrNotSet(val)}</td></tr>`;
        }

        const origin = window.location.origin;

        return `
<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<base href="${origin}/" />
<title>گزارش دانش‌آموز</title>
<style>
  @font-face {
    font-family: 'IRANSans';
    src: url('/fonts/IRANSansWeb_Light.woff2') format('woff2');
  }
  @page { size: A4; margin: 12mm; }
  body { font-family: IRANSans, sans-serif; color:#0f172a; margin:0; }
  .wrap { padding: 12px; }
  .head { display:flex; justify-content:space-between; align-items:flex-start; gap:12px; border:1px solid #e2e8f0; border-radius:12px; padding:12px; }
  .title { font-size:14px; font-weight:800; }
  .meta { font-size:14px; color:#64748b; margin-top:6px; }
  .badge { display:inline-block; padding:4px 10px; border-radius:999px; background:#bfdbfe; font-weight:800; font-size:14px; }
  .photo { width:90px; height:90px; border-radius:12px; border:1px solid #e2e8f0; object-fit:cover; }
  h3 { margin:14px 0 8px; font-size:14px; font-weight:900; background:#f1f5f9; padding:6px 10px; border-radius:10px; color:#94a3b8; text-align:center; }
  table { width:100%; border-collapse:collapse; }
  td { border:1px solid #e2e8f0; padding:8px; font-size:14px; vertical-align:top; }
  td.lbl { width:34%; background:#f8fafc; font-weight:800; color:#334155; }
  td.val { font-weight:700; }
  @media print { .no-print { display:none !important; } }
  .footer { margin-top:14px; text-align:center; color:#64748b; font-size:12px; }
</style>
</head>
<body>
<div class="wrap">
  <div class="head">
    <div>
      <div class="title">گزارش کامل دانش‌آموز</div>
      <div class="meta">نام و نام خانوادگی: <span class="badge">${valueOrNotSet(data.student?.fullName)}</span></div>
    </div>
    ${data.photoSrc ? `<img class="photo" src="${data.photoSrc}" />` : ""}
  </div>

  <h3>اطلاعات دانش‌آموز در سیستم</h3>
  <table>
    ${row("وضعیت دانش‌آموز", data.student?.status)}
    ${row("تاریخ تولد (شمسی)", data.student?.birthDateShamsi)}
    ${row("تاریخ ورود به طرح (شمسی)", data.student?.entryDateShamsi)}
    ${row("پایه تحصیلی", data.student?.grade)}
    ${row("نام مدرسه", data.student?.schoolName)}
    ${row("نام مربی", data.student?.coachName)}
    ${row("کد ملی", data.student?.nationalCode)}
    ${row("علت غیرفعال‌سازی", data.student?.inactiveReason)}
  </table>

  <h3>وضعیت شهریه و پرداخت</h3>
  <table>
    ${row("وضعیت پرداخت شهریه", data.tuition?.paymentStatusText)}
    ${row("شهریه مصوب شش‌ماهه", data.tuition?.approvedSixMonthTuitionText)}
    ${row("مبلغ پرداختی تا کنون", data.tuition?.paidAmountSoFarText)}
  </table>

  <h3>اطلاعات تکمیلی</h3>
  <table>
    ${row("وضعیت تملک", data.extra?.ownershipStatusText)}
    ${row("شماره دانش‌آموز", data.extra?.studentPhone)}
    ${row("شماره پدر", data.extra?.fatherPhone)}
    ${row("شماره مادر", data.extra?.motherPhone)}
    ${row("شغل پدر", data.extra?.fatherJob)}
    ${row("شغل مادر", data.extra?.motherJob)}
    ${row("آخرین معدل (عددی)", data.extra?.lastAverageScore)}
    ${row("آخرین معدل (توضیح)", data.extra?.lastAverageDescription)}
    ${row("آدرس منزل", data.extra?.homeAddress)}
  </table>

  <h3>عضویت در شبکه اجتماعی</h3>
  <table>
    ${row("وضعیت عضویت والدین در ایتا", data.social?.isParentInEitaaText)}
  </table>

  <h3>وضعیت فرم‌ها</h3>
  <table>
    <tr><td class="lbl">عنوان فرم</td><td class="val">وضعیت</td></tr>
    ${formsRows}
  </table>

  <div class="footer">تاریخ و ساعت چاپ: ${valueOrNotSet(data.generatedAt)}</div>

  <div id="reportActions" class="no-print" style="margin-top:12px; display:flex; gap:8px; justify-content:center;">
    <button id="btnPrint" style="font-family: IRANSans; padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">دریافت خروجی اطلاعات</button>
    <button id="btnClose" style="font-family: IRANSans; padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">توقف و بازگشت</button>
  </div>
</div>

<script>
(function(){
  const actions = document.getElementById('reportActions');
  const btnPrint = document.getElementById('btnPrint');
  const btnClose = document.getElementById('btnClose');

  function hideActions(){ if(actions) actions.style.display = 'none'; }
  function showActions(){ if(actions) actions.style.display = 'flex'; }

  window.addEventListener('beforeprint', hideActions);
  window.addEventListener('afterprint', showActions);

  if (btnPrint){
    btnPrint.addEventListener('click', function(){
      hideActions();
      setTimeout(function(){ window.print(); }, 50);
    });
  }
  if (btnClose){
    btnClose.addEventListener('click', function(){
      window.close();
    });
  }
})();
<\/script>

</body>
</html>`;
    }

    function openReportWindow(html) {
        const w = window.open("", "_blank");
        if (!w) {
            if (hasSwal()) Swal.fire({ icon: "error", title: "خطا", text: "Popup بلاک شده. اجازه باز شدن پنجره جدید را بده." });
            else alert("Popup بلاک شده. اجازه باز شدن پنجره جدید را بده.");
            return;
        }
        w.document.open();
        w.document.write(html);
        w.document.close();
    }

    // ---------------------------
    // PUBLIC: Details report (DOM)
    // ---------------------------
    window.generateStudentDetailsPdfReport = function () {
        try {
            const data = collectReportDataFromDetailsDom();   // ✅ همون روش مطمئن شما
            const html = buildReportHtml(data);
            openReportWindow(html);
        } catch (e) {
            console.error(e);
            alert("خطا در تولید گزارش. کنسول را بررسی کن.");
        }
    };

    // ---------------------------
    // PUBLIC: Index report flow (Swal -> fetch -> report)
    // ---------------------------
    window.openStudentsReportSwal = async function () {
        if (!hasSwal()) {
            alert("SweetAlert2 لود نشده است. لطفاً اسکریپت Swal را در Index اضافه کن.");
            return;
        }

        const { value: choice } = await Swal.fire({
            title: "گزارش دانش‌آموزان",
            text: "نوع گزارش را انتخاب کنید:",
            icon: "info",
            allowOutsideClick: false,
            animation: true,
            allowEscapeKey: true,
            showCancelButton: true,
            buttonsStyling: false,
            confirmButtonText: 'تأیید و ادامه',
            cancelButtonText: 'انصراف',
            customClass: {
                cancelButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-slate-100 font-bold text-sm text-slate-800 rounded hover:bg-slate-200 transition mt-3",
                confirmButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-teal-100/70 font-bold text-teal-800 text-sm rounded hover:bg-teal-200 transition mt-3",
            },
            reverseButtons: false,
            input: "radio",
            inputOptions: {
                all: "کل سیستم",
                national: "بر اساس کد ملی"
            },
            inputValidator: (v) => (!v ? "انتخاب یکی از  گزینه ها الزامیست." : null)
        });

        if (!choice) return;

        if (choice === "all") {
            Swal.fire({
                icon: "info",
                title: "سِی کاکو...!",
                text: "گزارش فعلاً بر اساس کد ملیه...!",
                confirmButtonText: 'قبول و بازگشت',
                buttonsStyling: false,
                customClass: {
                    confirmButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-rose-600 text-sm text-slate-100 rounded hover:bg-rose-700 transition mt-3"
                }
            });
            return;
        }

        const { value: nationalCodeRaw } = await Swal.fire({
            title: "گزارش بر اساس کد ملی",
            input: "text",
            inputLabel: "کد ملی دانش‌آموز را وارد کنید.",
            inputPlaceholder: "مثلاً 1234567890",
            allowOutsideClick: false,
            animation: true,
            allowEscapeKey: true,
            showCancelButton: true,
            buttonsStyling: false,
            confirmButtonText: 'ساخت و ایجاد گزارش',
            cancelButtonText: 'انصراف',
            customClass: {
                cancelButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-slate-100 font-bold text-sm text-slate-800 rounded hover:bg-slate-200 transition mt-3",
                confirmButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-teal-100/70 font-bold text-teal-800 text-sm rounded hover:bg-teal-200 transition mt-3",
            },
            reverseButtons: false,
            inputAttributes: {
                inputmode: "numeric",
                maxlength: "10",
                autocapitalize: "off",
                autocorrect: "off"
            },
            preConfirm: (v) => {
                const nc = cleanNationalCode(v);
                if (!nc) {
                    Swal.showValidationMessage("کد ملی دانش‌آموز را وارد کنید.");
                    return false;
                }
                if (nc.length !== 10) {
                    Swal.showValidationMessage("خطا... کد ملی باید ۱۰ رقم باشد.");
                    return false;
                }
                return nc;
            }
        });

        if (!nationalCodeRaw) return;
        const nationalCode = cleanNationalCode(nationalCodeRaw);

        Swal.fire({
            title: "در حال ساخت گزارش...",
            html: "لطفاً چند لحظه صبر کنید",
            allowOutsideClick: false,
            allowEscapeKey: false,
            didOpen: async () => {
                Swal.showLoading();
                try {
                    await sleep(900);

                    const raw = await fetchReportDataByNationalCode(nationalCode);
                    const normalized = normalizePayload(raw);      // ✅ اینجا مشکل "ثبت نشده" حل می‌شود
                    const html = buildReportHtml(normalized);
                    openReportWindow(html);

                    Swal.close();
                } catch (e) {
                    Swal.fire({ icon: "error", title: "خطا", text: e.message || "خطا در تولید گزارش" });
                }
            }
        });
    };

    // ---------------------------
    // Bind button on Index (NO onclick needed)
    // ---------------------------
    document.addEventListener("DOMContentLoaded", function () {
        const btn = document.getElementById("btnReports");
        if (!btn) return;
        btn.addEventListener("click", function () {
            window.openStudentsReportSwal();
        });
    });

})();
