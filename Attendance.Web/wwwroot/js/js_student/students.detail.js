//(function () {
//    // ---------------------------
//    // Helpers
//    // ---------------------------
//    function normText(s) {
//        return (s || "")
//            .replace(/\s+/g, " ")
//            .replace(/[:：]\s*$/, "")
//            .trim();
//    }

//    function findValueByLabel(labelText) {
//        // روی تمام <p> ها می‌گردیم (طبق کد View شما)
//        // و اگر با "label:" شروع شد، مقدار بعد از آن را برمی‌داریم
//        const ps = Array.from(document.querySelectorAll("p"));
//        for (const p of ps) {
//            const t = normText(p.textContent);
//            // مثال: "نام و نام خانوادگی: محمد ..."
//            if (t.startsWith(labelText)) {
//                // اگر span داخل p باشد، اولویت با span ها
//                const spans = Array.from(p.querySelectorAll("span"));
//                if (spans.length) {
//                    // آخرین span معمولاً مقدار واقعی است
//                    const last = spans[spans.length - 1];
//                    const v = normText(last.textContent);
//                    if (v) return v;
//                }
//                // fallback: متن بعد از label
//                const idx = t.indexOf(":");
//                if (idx >= 0) return normText(t.slice(idx + 1));
//                return t;
//            }
//        }
//        return "ثبت نشده";
//    }

//    function getStatusActive() {
//        // وضعیت "فعال/غیرفعال" در Details شما با span سبز/قرمز است
//        const green = document.querySelector("span.bg-green-100");
//        const rose = document.querySelector("span.bg-rose-100");
//        const tg = green ? normText(green.textContent) : "";
//        const tr = rose ? normText(rose.textContent) : "";
//        if (tg === "فعال") return "فعال";
//        if (tr === "غیرفعال") return "غیرفعال";
//        // fallback با label
//        return findValueByLabel("وضعیت دانش آموز در سیستم");
//    }

//    function getEitaaMembership() {
//        // چون شما مشکل داشتی و تغییرش دادی به حالت لیست کشویی/نمایشی
//        // ما با متن‌های رایج می‌گردیم:
//        // "عضو هستند" / "عضو نیستند"
//        const fullText = normText(document.body.innerText);
//        if (fullText.includes("عضو هستند")) return "عضو هستند";
//        if (fullText.includes("عضو نیستند")) return "عضو نیستند";

//        // fallback از label
//        // (اگر توی صفحه label مشخص داری، متنش را اینجا تنظیم کن)
//        return "ثبت نشده";
//    }

//    function getFormsStatus() {
//        // از روی بلوک فرم‌ها: در View شما "تکمیل شده / تکمیل نشده" داخل span هاست
//        // ما با labelهای دقیق خودت می‌گیریم:
//        return [
//            { label: "فرم تعهدنامه", value: findValueByLabel("فرم تعهدنامه") },
//            { label: "فرم مصاحبه دانش‌آموز", value: findValueByLabel("فرم مصاحبه دانش‌آموز") },
//            { label: "فرم مصاحبه والدین", value: findValueByLabel("فرم مصاحبه والدین") },
//            { label: "آزمون استعدادیابی", value: findValueByLabel("آزمون استعدادیابی") },
//            { label: "فرم روانشناسی", value: findValueByLabel("فرم روانشناسی") },
//            { label: "آزمون هوش", value: findValueByLabel("آزمون هوش") },
//            { label: "آزمون وارک", value: findValueByLabel("آزمون وارک") }
//        ];
//    }

//    function safeMoneyFromLabel(label) {
//        const v = findValueByLabel(label);
//        // اگر مثل "1,000,000 تومان" یا "۱,۰۰۰,۰۰۰ تومان" باشد همان را نگه می‌داریم
//        return v && v !== "ثبت نشده" ? v : "ثبت نشده";
//    }

//    // ---------------------------
//    // Collect Data from Details page
//    // ---------------------------
//    function collectReportData() {
//        const name = normText(
//            (document.querySelector("h2 span.bg-blue-200, h2 span.bg-blue-100, h2 span.bg-amber-300") || {}).textContent
//        ) || (findValueByLabel("نام و نام خانوادگی") || "—");

//        // عکس
//        const img = document.querySelector("img[alt*='عکس'], img[alt*='student'], img.h-24.w-24, img.object-cover");
//        const photoSrc = img ? img.getAttribute("src") : "";

//        return {
//            generatedAt: new Date().toLocaleString("fa-IR"),
//            student: {
//                fullName: name,
//                status: getStatusActive(),
//                birthDate: findValueByLabel("تاریخ تولد"),
//                entryDate: findValueByLabel("تاریخ ورود به طرح"),
//                grade: findValueByLabel("پایه تحصیلی"),
//                school: findValueByLabel("نام مدرسه"),
//                coach: findValueByLabel("نام مربی"),
//                //className: findValueByLabel("کلاس"), // اگر در Details نمایش می‌دهی
//                nationalCode: findValueByLabel("کد ملی"),
//                inactiveReason: findValueByLabel("علت غیرفعال‌سازی")
//            },
//            tuition: {
//                paymentStatus: findValueByLabel("وضعیت پرداخت شهریه"),
//                approved: safeMoneyFromLabel("شهریه مصوبه شش‌ماهه"),
//                paidSoFar: safeMoneyFromLabel("هزینه پرداختی تا کنون") // اگر فقط وقتی InProgress نمایش میدی، ممکنه "ثبت نشده" شود
//            },
//            extra: {
//                ownership: findValueByLabel("وضعیت تملک"),
//                studentPhone: findValueByLabel("شماره دانش آموز"),
//                fatherPhone: findValueByLabel("شماره پدر دانش آموز"),
//                motherPhone: findValueByLabel("شماره مادر دانش آموز"),
//                fatherJob: findValueByLabel("شغل پدر"),
//                motherJob: findValueByLabel("شغل مادر"),
//                lastAvgDesc: findValueByLabel("آخرین معدل (توضیح متنی)"),
//                lastAvgScore: findValueByLabel("آخرین معدل (عددی)"),
//                address: findValueByLabel("آدرس منزل")
//            },
//            social: {
//                eitaa: getEitaaMembership()
//            },
//            forms: getFormsStatus(),
//            photoSrc
//        };
//    }

//    // ---------------------------
//    // Build Report (HTML string but generated ONLY by JS)
//    // ---------------------------
//    function buildReportHtml(data) {
//        // هیچ فایل HTML جدا نداریم — فقط JS رشته می‌سازد.
//        const formsRows = data.forms
//            .map(f => `<tr><td>${f.label}</td><td>${f.value}</td></tr>`)
//            .join("");

//        function row(label, val) {
//            return `<tr><td class="lbl">${label}</td><td class="val">${val || "ثبت نشده"}</td></tr>`;
//        }

//        return `
//<!doctype html>
//<html lang="fa" dir="rtl">
//<head>
//<meta charset="utf-8"/>
//<meta name="viewport" content="width=device-width,initial-scale=1"/>
//<title>گزارش دانش‌آموز</title>
//<style>
//   @font-face {
//     font-family: 'IRANSans';
//     src: url('/fonts/IRANSansWeb_Light.woff2') format('truetype');
// }
//  @page { size: A4; margin: 12mm; }
//  body { font-family: IRANSans, sans-serif; color:#0f172a; margin:0; }
//  .wrap { padding: 12px; }
//  .head { display:flex; justify-content:space-between; align-items:flex-start; gap:12px; border:1px solid #e2e8f0; border-radius:12px; padding:12px; }
//  .title { font-size:16px; font-weight:800; }
//  .meta { font-size:14px; color:#64748b; margin-top:6px; }
//  .badge { display:inline-block; padding:4px 10px; border-radius:999px; background:#bfdbfe; font-weight:800; font-size:14px; }
//  .photo { width:90px; height:90px; border-radius:12px; border:1px solid #e2e8f0; object-fit:cover; }
//  h3 { margin:14px 0 8px; font-size:14px; font-weight:900; background:#f1f5f9; padding:6px 10px; border-radius:10px; color:#94a3b8; text-align:center; }
//  table { width:100%; border-collapse:collapse; }
//  td { border:1px solid #e2e8f0; padding:8px; font-size:14px; vertical-align:top; }
//  td.lbl { width:34%; background:#f8fafc; font-weight:800; color:#334155; }
//  td.val { font-weight:700; }
//  .two { display:grid; grid-template-columns:1fr 1fr; gap:10px; }
//  .box { border:1px dashed #e2e8f0; border-radius:12px; padding:10px; }
//  @media print { .no-print { display:none; } }
//</style>
//</head>
//<body>
//<div class="wrap">
//  <div class="head">
//    <div>
//      <div class="title">گزارش کامل دانش‌آموز</div>
//      <div class="meta">تاریخ تولید گزارش: ${data.generatedAt}</div>
//      <div class="meta">نام و نام خانوادگی: <span class="badge">${data.student.fullName}</span></div>
//    </div>
//    ${data.photoSrc ? `<img class="photo" src="${data.photoSrc}" />` : ""}
//  </div>

//  <h3>اطلاعات دانش‌آموز در سیستم</h3>
//  <table>
//    ${row("وضعیت دانش‌آموز", data.student.status)}
//    ${row("تاریخ تولد (شمسی)", data.student.birthDate)}
//    ${row("تاریخ ورود به طرح (شمسی)", data.student.entryDate)}
//    ${row("پایه تحصیلی", data.student.grade)}
//    ${row("نام مدرسه", data.student.school)}
//    ${row("نام مربی", data.student.coach)}
//    ${row("کد ملی", data.student.nationalCode)}
//    ${row("علت غیرفعال‌سازی", data.student.inactiveReason)}
//  </table>

//  <h3>وضعیت شهریه و پرداخت</h3>
//  <table>
//    ${row("وضعیت پرداخت شهریه", data.tuition.paymentStatus)}
//    ${row("شهریه مصوب شش‌ماهه", data.tuition.approved)}
//    ${row("مبلغ پرداختی تا کنون", data.tuition.paidSoFar)}
//  </table>

//  <h3>اطلاعات تکمیلی</h3>
//  <table>
//    ${row("وضعیت تملک", data.extra.ownership)}
//    ${row("شماره دانش‌آموز", data.extra.studentPhone)}
//    ${row("شماره پدر", data.extra.fatherPhone)}
//    ${row("شماره مادر", data.extra.motherPhone)}
//    ${row("شغل پدر", data.extra.fatherJob)}
//    ${row("شغل مادر", data.extra.motherJob)}
//    ${row("آخرین معدل (عددی)", data.extra.lastAvgScore)}
//    ${row("آخرین معدل (توضیح)", data.extra.lastAvgDesc)}
//    ${row("آدرس منزل", data.extra.address)}
//  </table>

//  <h3>عضویت در شبکه اجتماعی</h3>
//  <table>
//    ${row("وضعیت عضویت والدین در ایتا", data.social.eitaa)}
//  </table>

//  <h3>وضعیت فرم‌ها</h3>
//  <table>
//    <tr><td class="lbl">عنوان فرم</td><td class="val">وضعیت</td></tr>
//    ${formsRows}
//  </table>

//  <div class="no-print" style="margin-top:12px; display:flex; gap:8px; justify-center:flex-center;">
//    <button onclick="window.print()" style="font-family: IRANSans; padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">دریافت خروجی اطلاعات</button>
//    <button onclick="window.close()" style="font-family: IRANSans; padding:8px 12px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:800;">توقف و بازگشت</button>
//  </div>
//</div>
//</body>
//</html>`;
//    }

//    // ---------------------------
//    // Public function: Generate & Print
//    // ---------------------------
//    window.generateStudentDetailsPdfReport = function () {
//        try {
//            const data = collectReportData();
//            const html = buildReportHtml(data);

//            const w = window.open("", "_blank");
//            if (!w) {
//                alert("Popup بلاک شده. لطفاً اجازه‌ی باز شدن پنجره جدید را بده.");
//                return;
//            }

//            w.document.open();
//            w.document.write(html);
//            w.document.close();

//            // اگر خواستی اتوماتیک چاپ کند:
//            // setTimeout(() => w.print(), 350);
//        } catch (e) {
//            console.error(e);
//            alert("خطا در تولید گزارش. کنسول را بررسی کن.");
//        }
//    };
//})();
(function () {
    // ---------------------------
    // Helpers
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

    function getFormsStatus() {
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

    // ---------------------------
    // Collect Data from Details page
    // ---------------------------
    function collectReportData() {
        const name = normText(
            (document.querySelector("h2 span.bg-blue-200, h2 span.bg-blue-100, h2 span.bg-amber-300") || {}).textContent
        ) || (findValueByLabel("نام و نام خانوادگی") || "—");

        const img = document.querySelector("img[alt*='عکس'], img[alt*='student'], img.h-24.w-24, img.object-cover");
        const photoSrc = img ? img.getAttribute("src") : "";

        return {
            generatedAt: new Date().toLocaleString("fa-IR"),
            student: {
                fullName: name,
                status: getStatusActive(),
                birthDate: findValueByLabel("تاریخ تولد"),
                entryDate: findValueByLabel("تاریخ ورود به طرح"),
                grade: findValueByLabel("پایه تحصیلی"),
                school: findValueByLabel("نام مدرسه"),
                coach: findValueByLabel("نام مربی"),
                nationalCode: findValueByLabel("کد ملی"),
                inactiveReason: findValueByLabel("علت غیرفعال‌سازی")
            },
            tuition: {
                paymentStatus: findValueByLabel("وضعیت پرداخت شهریه"),
                approved: safeMoneyFromLabel("شهریه مصوبه شش‌ماهه"),
                paidSoFar: safeMoneyFromLabel("هزینه پرداختی تا کنون")
            },
            extra: {
                ownership: findValueByLabel("وضعیت تملک"),
                studentPhone: findValueByLabel("شماره دانش آموز"),
                fatherPhone: findValueByLabel("شماره پدر دانش آموز"),
                motherPhone: findValueByLabel("شماره مادر دانش آموز"),
                fatherJob: findValueByLabel("شغل پدر"),
                motherJob: findValueByLabel("شغل مادر"),
                lastAvgDesc: findValueByLabel("آخرین معدل (توضیح متنی)"),
                lastAvgScore: findValueByLabel("آخرین معدل (عددی)"),
                address: findValueByLabel("آدرس منزل")
            },
            social: {
                eitaa: getEitaaMembership()
            },
            forms: getFormsStatus(),
            photoSrc
        };
    }

    // ---------------------------
    // Build Report (HTML string but generated ONLY by JS)
    // ---------------------------
    function buildReportHtml(data) {
        const formsRows = data.forms
            .map(f => `<tr><td>${f.label}</td><td>${f.value}</td></tr>`)
            .join("");

        function row(label, val) {
            return `<tr><td class="lbl">${label}</td><td class="val">${val || "ثبت نشده"}</td></tr>`;
        }

        return `
<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<title>گزارش دانش‌آموز</title>
<style>
   @font-face {
     font-family: 'IRANSans';
     src: url('/fonts/IRANSansWeb_Light.woff2') format('truetype');
 }
  @page { size: A4; margin: 12mm; }
  body { font-family: IRANSans, sans-serif; color:#0f172a; margin:0; }
  .wrap { padding: 12px; }
  .head { display:flex; justify-content:space-between; align-items:flex-start; gap:12px; border:1px solid #e2e8f0; border-radius:12px; padding:12px; }
  .title { font-size:16px; font-weight:800; }
  .meta { font-size:14px; color:#64748b; margin-top:6px; }
  .badge { display:inline-block; padding:4px 10px; border-radius:999px; background:#bfdbfe; font-weight:800; font-size:14px; }
  .photo { width:90px; height:90px; border-radius:12px; border:1px solid #e2e8f0; object-fit:cover; }
  h3 { margin:14px 0 8px; font-size:14px; font-weight:900; background:#f1f5f9; padding:6px 10px; border-radius:10px; color:#94a3b8; text-align:center; }
  table { width:100%; border-collapse:collapse; }
  td { border:1px solid #e2e8f0; padding:8px; font-size:14px; vertical-align:top; }
  td.lbl { width:34%; background:#f8fafc; font-weight:800; color:#334155; }
  td.val { font-weight:700; }
  .box { border:1px dashed #e2e8f0; border-radius:12px; padding:10px; }
  @media print { .no-print { display:none !important; } }
</style>
</head>
<body>
<div class="wrap">
  <div class="head">
    <div>
      <div class="title">گزارش کامل دانش‌آموز</div>
      <div class="meta">تاریخ تولید گزارش: ${data.generatedAt}</div>
      <div class="meta">نام و نام خانوادگی: <span class="badge">${data.student.fullName}</span></div>
    </div>
    ${data.photoSrc ? `<img class="photo" src="${data.photoSrc}" />` : ""}
  </div>

  <h3>اطلاعات دانش‌آموز در سیستم</h3>
  <table>
    ${row("وضعیت دانش‌آموز", data.student.status)}
    ${row("تاریخ تولد (شمسی)", data.student.birthDate)}
    ${row("تاریخ ورود به طرح (شمسی)", data.student.entryDate)}
    ${row("پایه تحصیلی", data.student.grade)}
    ${row("نام مدرسه", data.student.school)}
    ${row("نام مربی", data.student.coach)}
    ${row("کد ملی", data.student.nationalCode)}
    ${row("علت غیرفعال‌سازی", data.student.inactiveReason)}
  </table>

  <h3>وضعیت شهریه و پرداخت</h3>
  <table>
    ${row("وضعیت پرداخت شهریه", data.tuition.paymentStatus)}
    ${row("شهریه مصوب شش‌ماهه", data.tuition.approved)}
    ${row("مبلغ پرداختی تا کنون", data.tuition.paidSoFar)}
  </table>

  <h3>اطلاعات تکمیلی</h3>
  <table>
    ${row("وضعیت تملک", data.extra.ownership)}
    ${row("شماره دانش‌آموز", data.extra.studentPhone)}
    ${row("شماره پدر", data.extra.fatherPhone)}
    ${row("شماره مادر", data.extra.motherPhone)}
    ${row("شغل پدر", data.extra.fatherJob)}
    ${row("شغل مادر", data.extra.motherJob)}
    ${row("آخرین معدل (عددی)", data.extra.lastAvgScore)}
    ${row("آخرین معدل (توضیح)", data.extra.lastAvgDesc)}
    ${row("آدرس منزل", data.extra.address)}
  </table>

  <h3>عضویت در شبکه اجتماعی</h3>
  <table>
    ${row("وضعیت عضویت والدین در ایتا", data.social.eitaa)}
  </table>

  <h3>وضعیت فرم‌ها</h3>
  <table>
    <tr><td class="lbl">عنوان فرم</td><td class="val">وضعیت</td></tr>
    ${formsRows}
  </table>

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

  // ✅ وقتی چاپ شروع می‌شود، دکمه‌ها را مخفی کن
  window.addEventListener('beforeprint', hideActions);

  // ✅ بعد از پایان چاپ (حتی اگر Cancel شد)، دکمه‌ها را برگردان
  window.addEventListener('afterprint', showActions);

  // ✅ کلیک روی دریافت خروجی: مخفی -> print -> برگشت با afterprint
  if (btnPrint){
    btnPrint.addEventListener('click', function(){
      hideActions();
      setTimeout(function(){ window.print(); }, 50);
    });
  }

  // توقف و بازگشت
  if (btnClose){
    btnClose.addEventListener('click', function(){
      window.close();
    });
  }
})();
</script>

</body>
</html>`;
    }

    // ---------------------------
    // Public function: Generate & Print
    // ---------------------------
    window.generateStudentDetailsPdfReport = function () {
        try {
            const data = collectReportData();
            const html = buildReportHtml(data);

            const w = window.open("", "_blank");
            if (!w) {
                alert("Popup بلاک شده. لطفاً اجازه‌ی باز شدن پنجره جدید را بده.");
                return;
            }

            w.document.open();
            w.document.write(html);
            w.document.close();

            // اگر خواستی اتوماتیک چاپ کند:
            // setTimeout(() => w.print(), 350);
        } catch (e) {
            console.error(e);
            alert("خطا در تولید گزارش. کنسول را بررسی کن.");
        }
    };
})();
