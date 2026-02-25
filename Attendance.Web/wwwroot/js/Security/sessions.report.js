(function () {
    function valueOrNotSet(v) {
        return (v === null || v === undefined || String(v).trim() === "") ? "ثبت نشده" : String(v);
    }

    function nowShamsiDateTime() {
        return new Date().toLocaleString("fa-IR");
    }

    async function fetchReport(id) {
        const url = `/Security/SessionReportData?id=${encodeURIComponent(id)}`;
        const res = await fetch(url, { method: "GET", headers: { "Accept": "application/json" } });

        let data = null;
        try { data = await res.json(); } catch (_) { }

        if (!res.ok || !data || data.ok !== true) {
            const msg = (data && data.message) ? data.message : `خطا در دریافت اطلاعات (کد: ${res.status})`;
            throw new Error(msg);
        }
        return data.payload;
    }

    function row(label, val) {
        return `<tr><td class="lbl">${label}</td><td class="val">${valueOrNotSet(val)}</td></tr>`;
    }

    function buildHtml(payload) {
        const p = payload || {};
        const s = p.session || {};

        const origin = window.location.origin;

        return `
<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<base href="${origin}/" />
<title>گزارش امنیتی نشست</title>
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
  h3 { margin:14px 0 8px; font-size:14px; font-weight:900; background:#f1f5f9; padding:6px 10px; border-radius:10px; color:#94a3b8; text-align:center; }
  table { width:100%; border-collapse:collapse; }
  td { border:1px solid #e2e8f0; padding:8px; font-size:14px; vertical-align:top; }
  td.lbl { width:34%; background:#f8fafc; font-weight:800; color:#334155; }
  td.val { font-weight:700; }
  .footer { margin-top:14px; text-align:center; color:#64748b; font-size:12px; }
  @media print { .no-print { display:none !important; } }
</style>
</head>
<body>
<div class="wrap">
  <div class="head">
    <div>
      <div class="title">گزارش امنیتی نشست</div>
      <div class="meta">کاربر: <span class="badge">${valueOrNotSet(s.userName)}</span></div>
      <div class="meta">Session ID: <span class="badge">${valueOrNotSet(s.id)}</span></div>
    </div>
  </div>

  <h3>مشخصات ورود</h3>
  <table>
    ${row("نقش هنگام ورود", s.roleAtLogin)}
    ${row("نوع ورود", s.isOtpLogin ? "OTP" : "Password")}
    ${row("نتیجه ورود", s.isSuccessLogin ? "موفق" : "ناموفق")}
    ${row("زمان ورود (شمسی)", s.loginAtShamsi)}
    ${row("زمان خروج (شمسی)", s.logoutAtShamsi)}
  </table>

  <h3>شبکه و دستگاه</h3>
  <table>
    ${row("IP", s.ip)}
    ${row("سیستم عامل", s.os)}
    ${row("مرورگر", s.browser)}
    ${row("User Agent", s.userAgent)}
  </table>

  <h3>وضعیت شبکه مشکوک</h3>
  <table>
    ${row("مشکوک بودن شبکه", s.isNetworkSuspected ? "بله" : "خیر")}
    ${row("علت (در صورت وجود)", s.networkSuspectReason)}
  </table>

  <div class="footer">تاریخ و ساعت چاپ: ${valueOrNotSet(p.generatedAt || nowShamsiDateTime())}</div>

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
    btnClose.addEventListener('click', function(){ window.close(); });
  }
})();
<\/script>

</body>
</html>`;
    }

    function openReportWindow(html) {
        const w = window.open("", "_blank");
        if (!w) {
            alert("Popup بلاک شده. اجازه باز شدن پنجره جدید را بده.");
            return;
        }
        w.document.open();
        w.document.write(html);
        w.document.close();
    }

    window.openSessionReport = async function (id) {
        try {
            const payload = await fetchReport(id);
            const html = buildHtml(payload);
            openReportWindow(html);
        } catch (e) {
            console.error(e);
            alert(e.message || "خطا در تولید گزارش");
        }
    };
})();
