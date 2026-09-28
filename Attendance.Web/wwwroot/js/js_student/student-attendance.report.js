(function () {
    // =========================================
    // Config (Edit ONLY if your routes differ)
    // =========================================
    const ENDPOINTS = {
        lookup: "/Attendance/StudentsLookup",
        reportData: "/Attendance/StudentAttendanceReport"
    };

    // =========================================
    // Helpers (Common)
    // =========================================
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
        return window.location.origin + "/" + url.replace(/^\.?\//, "");
    }

    function valueOrNotSet(v) {
        return (v === null || v === undefined || String(v).trim() === "") ? "ثبت نشده" : String(v);
    }

    function debounce(fn, ms) {
        let t = null;
        return (...args) => {
            clearTimeout(t);
            t = setTimeout(() => fn(...args), ms);
        };
    }

    function isValidShamsiDate(s) {
        s = (s || "").trim();
        s = faToEn(s);
        // 1400/07/01
        return /^\d{4}\/\d{2}\/\d{2}$/.test(s);
    }

    // ✅ Init Shamsi picker (bridge)
    function tryInitShamsiPicker(inputEl) {
        try {
            if (typeof window.initShamsiPicker === "function") {
                window.initShamsiPicker(inputEl, { yearFrom: 1370, yearTo: 1410 });
                return true;
            }
        } catch (_) { }
        return false;
    }

    // =========================================
    // Fetch helpers
    // =========================================
    async function fetchJsonOrThrow(url) {
        const res = await fetch(url, {
            method: "GET",
            headers: {
                "Accept": "application/json",
                "X-Requested-With": "XMLHttpRequest"
            }
        });

        const ct = (res.headers.get("content-type") || "").toLowerCase();
        const text = await res.text();

        if (!ct.includes("application/json")) {
            throw new Error(`پاسخ JSON نیست (احتمالاً View/Login برگشته). URL: ${url}`);
        }

        let data;
        try { data = JSON.parse(text); }
        catch { throw new Error("پاسخ JSON معتبر نیست."); }

        if (!res.ok || data?.ok === false) {
            throw new Error(data?.message || `خطا در دریافت اطلاعات (کد: ${res.status})`);
        }

        return data;
    }

    async function fetchStudentsLookup(q) {
        const url = `${ENDPOINTS.lookup}?q=${encodeURIComponent(q || "")}`;
        const data = await fetchJsonOrThrow(url);
        return data.items || [];
    }

    async function fetchAttendanceReportData(studentId, fromShamsi, toShamsi) {
        const url =
            `${ENDPOINTS.reportData}?studentId=${encodeURIComponent(studentId)}&fromShamsi=${encodeURIComponent(fromShamsi)}&toShamsi=${encodeURIComponent(toShamsi)}`;
        return await fetchJsonOrThrow(url);
    }

    // =========================================
    // 1) Pick Student (SWAL - like students.details.js)
    // =========================================
    async function pickStudentFromSwal() {
        let selectedId = "";
        let selectedNc = "";
        let selectedText = "";

        const result = await Swal.fire({
            title: "انتخاب دانش‌آموز",
            html: `
              <input id="stSearch" class="swal2-input rounded" placeholder="نام و نام خانوادگی را وارد نمایید." />
              <div id="stList" style="max-height:260px; overflow:auto; text-align:right; margin-top:12px;"></div>
              <div id="stHint" style="margin-top: 12px;text-align:center;/* font-weight: 800; */font-size: 14px;color: #0f172a;width: 100%;display:flex;border-radius: .55em;justify-content:space-between;gap:10px;padding:10px;border:1px solid #e2e8f0;background: #f1f5f9;cursor:pointer;text-align:right;font-family:inherit;">
                حداقل ۲ کاراکتر از نام دانش آموز وارد کنید…
              </div>
            `,
            confirmButtonText: 'تأیید و ادامه',
            cancelButtonText: 'انصراف و بازگشت',
            showCancelButton: true,
            allowOutsideClick: false,
            buttonsStyling: false,
            customClass: {
                actions: "flex gap-3 justify-center mt-5",
                cancelButton: "px-3 py-2 bg-slate-100 font-bold text-sm text-slate-800 rounded hover:bg-slate-200 transition focus:outline-none focus:ring-0",
                confirmButton: "px-3 py-2 bg-teal-100/70 font-bold text-teal-800 text-sm rounded hover:bg-teal-200 transition focus:outline-none focus:ring-0",
            },
            preConfirm: () => {
                if (!selectedId) {
                    Swal.showValidationMessage("لطفاً ابتدا یک دانش‌آموز را انتخاب کنید.");
                    return false;
                }
                return { studentId: selectedId, nationalCode: selectedNc, label: selectedText };
            },
            didOpen: () => {
                const input = document.getElementById("stSearch");
                const list = document.getElementById("stList");
                const hint = document.getElementById("stHint");

                const render = (items) => {
                    if (!items.length) {
                        list.innerHTML = `<div class="bg-rose-100 font-bold text-md text-rose-800 rounded" style="padding:13px;">چنین مشخصاتی یافت نشد.</div>`;
                        return;
                    }

                    list.innerHTML = items.map(x => `
                      <button type="button"
                        data-id="${(x.id ?? "")}"
                        data-nc="${(x.nationalCode || "")}"
                        style="width: 100%;display: flex;border-radius: 0.55em;justify-content: space-between;gap: 10px;padding: 10px;/* border: 1px solid rgb(226, 232, 240); */background: #ccfbf1b3;cursor: pointer;text-align: right;margin-bottom: 8px;font-family: inherit;">
                        <span style="font-weight:900; color:#0f766e;">${(x.fullName || "—")}</span>
                        <span style="font-weight:800; color:#0f766e;">${(x.nationalCode || "—")}</span>
                      </button>
                    `).join("");

                    list.querySelectorAll("button[data-id]").forEach(btn => {
                        btn.addEventListener("click", () => {
                            selectedId = btn.getAttribute("data-id") || "";
                            selectedNc = btn.getAttribute("data-nc") || "";
                            selectedText = btn.innerText.replace(/\s+/g, " ").trim();

                            list.querySelectorAll("button").forEach(b => b.style.background = "#fff");
                            btn.style.background = "#ccfbf1b3";

                            hint.textContent = `دانش آموز انتخاب شده : ${selectedText}`;
                            hint.style.background = "#ccfbf1b3";
                        });
                    });
                };

                const load = debounce(async () => {
                    const q = (input.value || "").trim();
                    selectedId = "";
                    selectedNc = "";
                    selectedText = "";

                    if (q.length < 2) {
                        hint.textContent = "حداقل ۲ کاراکتر وارد کنید…";
                        list.innerHTML = "";
                        return;
                    }

                    hint.textContent = "در حال جستجو...";
                    try {
                        const items = await fetchStudentsLookup(q);
                        render(items);
                        hint.textContent = "لطفاً دانش‌آموز را انتخاب کنید.";
                    } catch (e) {
                        list.innerHTML = `<div class="bg-rose-100 font-bold text-md text-rose-800 rounded" style="padding:10px;">${e.message || "خطا"}</div>`;
                        hint.textContent = "";
                    }
                }, 250);

                input.addEventListener("input", load);
                input.focus();
            }
        });

        if (!result.isConfirmed) return null;
        return result.value; // {studentId, nationalCode, label}
    }

    // =========================================
    // 2) Pick Date Range in SWAL (with shamsi picker)
    // =========================================
    async function pickDateRangeFromSwal() {
        let fromVal = "";
        let toVal = "";

        const result = await Swal.fire({
            title: "انتخاب بازه تاریخ (شمسی)",
            html: `
          <div style="text-align:right; margin-top:8px;">
            <div style="display:flex; gap:12px; align-items:flex-start; justify-content:space-between; flex-wrap:wrap;">
              
              <div style="flex:1; min-width:240px;">
                <label style="display:block; font-weight:900; color:#0f172a; margin-bottom:6px;">از تاریخ</label>
                <input id="fromShamsi" class="swal2-input"
                       style="margin:0; width:100%; direction:ltr; text-align:center;"
                       placeholder="تاریخ شروع" />
              </div>

              <div style="flex:1; min-width:240px;">
                <label style="display:block; font-weight:900; color:#0f172a; margin-bottom:6px;">تا تاریخ</label>
                <input id="toShamsi" class="swal2-input"
                       style="margin:0; width:100%; direction:ltr; text-align:center;"
                       placeholder="تاریخ پایان" />
              </div>

            </div>

            <div style="margin-top:12px; font-size:13px; color:#64748b; text-align:right;">
              نکته: فرمت تاریخ باید به صورت <b>1400/00/00</b> باشد.
            </div>
          </div>
        `,
            showCancelButton: true,
            allowOutsideClick: false,
            confirmButtonText: 'تأیید و پیش نمایش گزارش',
            cancelButtonText: 'انصراف و بازگشت',
            buttonsStyling: false,
            customClass: {
                actions: "flex gap-3 justify-center mt-5",
                cancelButton: "px-3 py-2 bg-slate-100 font-bold text-sm text-slate-800 rounded hover:bg-slate-200 transition focus:outline-none focus:ring-0",
                confirmButton: "px-3 py-2 bg-teal-100/70 font-bold text-teal-800 text-sm rounded hover:bg-teal-200 transition focus:outline-none focus:ring-0",
            },
            didOpen: () => {
                const from = document.getElementById("fromShamsi");
                const to = document.getElementById("toShamsi");

                // ✅ فقط وقتی کاربر کلیک/فوکوس کرد، پیکر init شود (و فقط یکبار)
                const attachLazyPicker = (inputEl) => {
                    if (!inputEl) return;

                    const initOnce = () => {
                        if (inputEl.dataset.pickerInit === "1") return;
                        inputEl.dataset.pickerInit = "1";

                        // اگر initShamsiPicker وجود دارد، همین کافیست:
                        if (typeof window.initShamsiPicker === "function") {
                            window.initShamsiPicker(inputEl, { yearFrom: 1370, yearTo: 1410 });
                        }
                    };

                    inputEl.addEventListener("click", initOnce, { once: false });
                    inputEl.addEventListener("focus", initOnce, { once: false });
                };

                attachLazyPicker(from);
                attachLazyPicker(to);

                // فوکوس اولیه صرفاً روی اولی (بدون باز شدن picker)
                from && from.focus();
            },
            preConfirm: () => {
                const from = document.getElementById("fromShamsi");
                const to = document.getElementById("toShamsi");

                fromVal = (from?.value || "").trim();
                toVal = (to?.value || "").trim();

                fromVal = faToEn(fromVal);
                toVal = faToEn(toVal);

                if (!isValidShamsiDate(fromVal) || !isValidShamsiDate(toVal)) {
                    Swal.showValidationMessage("لطفاً هر دو تاریخ را با فرمت صحیح (YYYY/MM/DD) وارد کنید.");
                    return false;
                }

                return { fromShamsi: fromVal, toShamsi: toVal };
            }
        });

        if (!result.isConfirmed) return null;
        return result.value;
    }

    function buildAttendanceReportHtml(payload) {
        // expected payload:
        // {
        //   generatedAt, student:{...}, fromShamsi,toShamsi,
        //   items:[{ photoSrc, fullName, nationalCode, sessionDateTimeShamsi, statusText, note, description }]
        // }

        const origin = window.location.origin;
        const genAt = payload?.generatedAt || nowShamsiDateTime();

        const st = payload?.student || {};
        const photo = makeAbsoluteUrl(st.photoSrc || "");

        const rows = (payload?.items || []).map((r, idx) => {
            const photoSrc = makeAbsoluteUrl(r.photoSrc || st.photoSrc || "");
            return `
              <tr>
                <td class="c">${idx + 1}</td>
                <td class="c">
                  ${photoSrc ? `<img class="img" src="${photoSrc}" />` : `<span class="muted">—</span>`}
                </td>
                <td class="r b">${valueOrNotSet(r.fullName || st.fullName)}</td>
                <td class="c">${valueOrNotSet(r.nationalCode || st.nationalCode)}</td>
                <td class="c">${valueOrNotSet(r.sessionDateTimeShamsi)}</td>
                <td class="c b">${valueOrNotSet(r.statusText)}</td>
                <td class="r">${valueOrNotSet(r.note)}</td>
                <td class="r">${valueOrNotSet(r.description)}</td>
              </tr>
            `;
        }).join("");

        const empty = `
          <tr>
            <td colspan="8" class="c muted" style="padding:14px;">
              هیچ رکوردی برای این بازه یافت نشد.
            </td>
          </tr>
        `;

        return `
<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<base href="${origin}/" />
<title>گزارش حضور و غیاب دانش‌آموز</title>
<style>
  @font-face { font-family: 'IRANSans'; src: url('/fonts/IRANSansWeb_Light.woff2') format('woff2'); }
  @page { size: A4 landscape; margin: 10mm; }
  body { font-family: IRANSans, sans-serif; color:#0f172a; margin:0; }
  .wrap { padding: 12px; }
  .head { display:flex; justify-content:space-between; align-items:flex-start; gap:12px; border:1px solid #e2e8f0; border-radius:12px; padding:12px; }
  .title { font-size:14px; font-weight:900; }
  .meta { font-size:13px; color:#64748b; margin-top:6px; line-height:1.9; }
  .badge { display:inline-block; padding:4px 10px; border-radius:999px; background:#bfdbfe; font-weight:900; font-size:13px; color:#0f172a; }
  .photo { width:70px; height:70px; border-radius:12px; border:1px solid #e2e8f0; object-fit:cover; }
  table { width:100%; border-collapse:collapse; margin-top:12px; }
  th, td { border:1px solid #e2e8f0; padding:8px; font-size:12.5px; vertical-align:top; }
  th { background:#f1f5f9; font-weight:900; color:#0f172a; text-align:center; }
  .c { text-align:center; }
  .r { text-align:right; }
  .b { font-weight:900; }
  .muted { color:#64748b; }
  .img { width:38px; height:38px; border-radius:10px; border:1px solid #e2e8f0; object-fit:cover; }
  @media print { .no-print { display:none !important; } }
  .footer { margin-top:10px; text-align:center; color:#64748b; font-size:12px; }
  button { font-family: IRANSans; }
  button:focus { outline:none !important; box-shadow:none !important; }
</style>
</head>
<body>
<div class="wrap">
  <div class="head">
    <div>
      <div class="title">گزارش حضور و غیاب دانش‌آموز</div>
      <div class="meta">
        نام و نام خانوادگی: <span class="badge">${valueOrNotSet(st.fullName)}</span><br/>
        کد ملی: <span class="badge">${valueOrNotSet(st.nationalCode)}</span><br/>
        بازه گزارش: <span class="badge">${valueOrNotSet(payload?.fromShamsi)} تا ${valueOrNotSet(payload?.toShamsi)}</span>
      </div>
    </div>
    ${photo ? `<img class="photo" src="${photo}" />` : ""}
  </div>

  <table>
    <thead>
      <tr>
        <th style="width:40px;">ردیف</th>
        <th style="width:60px;">تصویر</th>
        <th>نام و نام خانوادگی</th>
        <th style="width:110px;">کد ملی</th>
        <th style="width:170px;">تاریخ و ساعت جلسه (شمسی)</th>
        <th style="width:110px;">وضعیت حضور</th>
        <th>یادداشت</th>
        <th>توضیحات</th>
      </tr>
    </thead>
    <tbody>
      ${(payload?.items && payload.items.length) ? rows : empty}
    </tbody>
  </table>

  <div class="footer">تاریخ و ساعت چاپ: ${valueOrNotSet(genAt)}</div>

  <div id="reportActions" class="no-print" style="margin-top:12px; display:flex; gap:10px; justify-content:center;">
    <button id="btnPrint" style="padding:8px 14px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:900;">دریافت خروجی / چاپ</button>
    <button id="btnClose" style="padding:8px 14px; border-radius:10px; border:1px solid #e2e8f0; background:#f8fafc; font-weight:900;">توقف و بازگشت</button>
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
    btnClose.addEventListener('click', function(){ window.close(); });
  }
})();
<\/script>

</body>
</html>`;
    }
    function escapeHtml(s) {
        s = (s === null || s === undefined) ? "" : String(s);
        return s
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#039;");
    }

    function buildPreviewTableHtml(payload) {
        const st = payload?.student || {};
        const items = payload?.items || [];

        const header = `
    <div class="bg-white rounded-lg border p-6 space-y-4 mb-3">
        <div>
            <h2 class="text-xl text-slate-800 mb-3">
                پیش‌ نمایش گزارش حضور و غیاب دانش آموز:
                <span class="inline-block px-2 py-1 font-bold text-md bg-teal-100 text-teal-800 rounded">${escapeHtml(st.fullName || "")}</span>
            </h2>
        </div>

        <div class="flex items-center justify-between gap-4 w-full">
            <div class="w-full bg-slate-100/50 rounded-lg border border-dashed p-4">
                <div class="flex items-start gap-6 w-full">
                    <div class="flex-1 w-full min-w-0">
                        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 w-full">

                            <p class="text-sm font-bold text-slate-800 mb-3">
                                نام و نام خانوادگی :
                                <span class="px-9 py-1 text-slate-800 bg-blue-100 rounded">
                                    ${escapeHtml(st.fullName || "")}
                                </span>
                            </p>

                            <p class="text-sm font-bold text-slate-800 mb-3">
                                کد ملی :
                                <span class="px-3 py-1 text-slate-800 bg-blue-100 rounded">
                                    ${escapeHtml(st.nationalCode || "")}
                                </span>
                            </p>

                            <p class="text-sm font-bold text-slate-800 mb-3">
                                تعداد جلسات حضور :
                                <span class="px-3 py-1 text-slate-800 bg-blue-100 rounded">
                                    ${items.length}
                                </span>
                            </p>

                            <p class="text-sm font-bold text-slate-800 mb-3">
                                از تاریخ :
                                <span class="px-3 py-1 text-slate-800 bg-blue-100 rounded">
                                    ${escapeHtml(payload.fromShamsi || "")}
                                </span>
                            </p>

                            <p class="text-sm font-bold text-slate-800 mb-3">
                                تا تاریخ :
                                <span class="px-3 py-1 text-slate-800 bg-blue-100 rounded">
                                    ${escapeHtml(payload.toShamsi || "")}
                                </span>
                            </p>

                        </div>
                    </div>
                </div>
            </div>
        </div>
    </div>
`;

        if (!items.length) {
            return header + `
          <div style="padding:12px; background:#fff1f2; border:1px solid #fecdd3; color:#9f1239; border-radius:12px; font-weight:900; text-align:center;">
            هیچ رکوردی برای این بازه تاریخی جستجو شده در سیستم یافت نشد.
          </div>
        `;
        }

        const rows = items.slice(0, 200).map((r, i) => `
      <tr>
        <td style="text-align:center; padding:8px; border:1px solid #e2e8f0; font-weight:900;">${i + 1}</td>
        <td style="text-align:center; padding:8px; border:1px solid #e2e8f0; font-weight:900;">${escapeHtml(r.sessionDateTimeShamsi || "")}</td>
        <td style="text-align:center; padding:8px; border:1px solid #e2e8f0; font-weight:900;">
            ${escapeHtml(valueOrNotSet(r.statusText))}
        </td>

        <td style="text-align:center; padding:8px; border:1px solid #e2e8f0;">
            ${escapeHtml(valueOrNotSet(r.note))}
        </td>

        <td style="text-align:center; padding:8px; border:1px solid #e2e8f0;">
            ${escapeHtml(valueOrNotSet(r.description))}
        </td>
      </tr>
    `).join("");

        const warn = items.length > 200
            ? `<div style="margin-top:10px; font-size:12.5px; color:#64748b; text-align:right;">
             برای سبک شدن پیش‌نمایش، فقط <b>200</b> ردیف اول نمایش داده شد. (در خروجی چاپ همه موارد چاپ می‌شود)
           </div>`
            : "";

        return header + `
      <div style="max-height:340px; overflow:auto; border:1px solid #e2e8f0; border-radius:12px;">
        <table style="width:100%; border-collapse:collapse; font-size:13px;">
          <thead>
            <tr style="background:#f1f5f9;">
              <th style="padding:8px; border:1px solid #e2e8f0; width:46px;">ردیف</th>
              <th style="padding:8px; border:1px solid #e2e8f0; width:180px;">تاریخ/ساعت جلسه</th>
              <th style="padding:8px; border:1px solid #e2e8f0; width:120px;">وضعیت</th>
              <th style="padding:8px; border:1px solid #e2e8f0;">یادداشت</th>
              <th style="padding:8px; border:1px solid #e2e8f0;">توضیحات</th>
            </tr>
          </thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
      ${warn}
    `;
    }

    async function showPreviewThenPrint(payload) {
        const previewHtml = buildPreviewTableHtml(payload);

        const res = await Swal.fire({
            title: "",
            html: previewHtml,
            width: 920,
            showCancelButton: true,
            allowOutsideClick: false,
            confirmButtonText: "چاپ خروجی نهایی",
            cancelButtonText: "اتمام عملیات گزارش",
            buttonsStyling: false,
            customClass: {
                popup: "rounded-xl",
                actions: "flex gap-3 justify-center mt-5",
                cancelButton: "px-3 py-2 bg-slate-100 font-bold text-sm text-slate-800 rounded hover:bg-slate-200 transition focus:outline-none focus:ring-0",
                confirmButton: "px-3 py-2 bg-blue-600 font-bold text-sm text-white rounded hover:bg-blue-700 transition  focus:outline-none focus:ring-0"
            }
        });

        if (!res.isConfirmed) return;

        // ✅ حالا خروجی چاپ را باز کن
        const html = buildAttendanceReportHtml(payload);
        openReportWindow(html);
    }

    function openReportWindow(html) {
        const w = window.open("", "_blank");
        if (!w) {
            Swal.fire({ icon: "error", title: "خطا", text: "Popup بلاک شده. اجازه باز شدن پنجره جدید را بده." });
            return;
        }
        w.document.open();
        w.document.write(html);
        w.document.close();
    }

    // =========================================
    // Main Flow (SWAL steps -> Fetch -> Report)
    // =========================================
    async function openStudentAttendanceReportSwal() {
        if (!hasSwal()) {
            alert("SweetAlert2 لود نشده است.");
            return;
        }

        // Step 1: pick student
        const st = await pickStudentFromSwal();
        if (!st) return;

        // Step 2: pick date range
        const dr = await pickDateRangeFromSwal();
        if (!dr) return;

        // Step 3: loading + report
        Swal.fire({
            title: "در حال ساخت گزارش...",
            html: "لطفاً چند لحظه صبر کنید",
            allowOutsideClick: false,
            allowEscapeKey: false,
            didOpen: async () => {
                Swal.showLoading();
                try {
                    await sleep(300);

                    const raw = await fetchAttendanceReportData(st.studentId, dr.fromShamsi, dr.toShamsi);

                    // normalize expected output
                    // raw may be: { ok:true, payload:{...} }  OR {ok:true, items:[...], student:{...}}
                    const p = raw.payload || raw;

                    const payload = {
                        generatedAt: p.generatedAt || nowShamsiDateTime(),
                        fromShamsi: p.fromShamsi || dr.fromShamsi,
                        toShamsi: p.toShamsi || dr.toShamsi,
                        student: p.student || {
                            fullName: st.label ? st.label.split("\n")[0] : "",
                            nationalCode: st.nationalCode || ""
                        },
                        items: p.items || p.data || []
                    };

                    Swal.close();
                    await showPreviewThenPrint(payload);

                } catch (e) {
                    Swal.fire({
                        icon: "error",
                        title: "خطا",
                        text: (e && e.message) ? e.message : "خطا در تولید گزارش",
                        confirmButtonText: "متوجه شدم",
                        buttonsStyling: false,
                        customClass: {
                            actions: "flex justify-center mt-5",
                            confirmButton: "px-4 py-2 bg-rose-600 text-sm text-white rounded hover:bg-rose-700 transition focus:outline-none focus:ring-0"
                        }
                    });
                }
            }
        });
    }

    // =========================================
    // Bind button
    // =========================================
    document.addEventListener("DOMContentLoaded", function () {
        // ✅ اگر دکمه‌ات آی‌دی دیگری دارد اینجا عوضش کن
        const btn = document.getElementById("btnAttendanceReport");
        if (!btn) return;

        btn.addEventListener("click", function () {
            openStudentAttendanceReportSwal();
        });
    });

    // (optional) expose to window
    window.openStudentAttendanceReportSwal = openStudentAttendanceReportSwal;

})();
