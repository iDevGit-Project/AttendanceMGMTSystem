(function () {
    const endpoint = "/Security/AuditEventsReportData"; // همون متدی که الان JSON میده

    function esc(s) {
        if (s === null || s === undefined) return "";
        return String(s)
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;")
            .replaceAll("'", "&#039;");
    }

    function toCsvValue(v) {
        if (v === null || v === undefined) return "";
        const s = String(v).replace(/"/g, '""');
        return `"${s}"`;
    }

    function downloadCsv(filename, rows) {
        const csv = rows.join("\n");
        const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    }

    async function fetchAudit() {
        const res = await fetch(endpoint, {
            method: "GET",
            credentials: "same-origin",
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });

        const data = await res.json().catch(() => null);

        if (!res.ok || !data || data.ok !== true) {
            throw new Error((data && data.message) ? data.message : `خطا در دریافت داده‌ها (${res.status})`);
        }
        return data.items || [];
    }

    function buildReportHtml(items) {
        const total = items.length;

        const rows = items.map((x, i) => {
            return `
<tr class="border-b last:border-b-0">
  <td class="px-3 py-2 text-center text-slate-600">${total - i}</td>
  <td class="px-3 py-2 whitespace-nowrap">${esc(x.atShamsi || "—")}</td>
  <td class="px-3 py-2">${esc(x.userName || "—")}</td>
  <td class="px-3 py-2">${esc(x.role || "—")}</td>
  <td class="px-3 py-2">${esc(x.action || "—")}</td>
  <td class="px-3 py-2 text-center">${esc(x.method || "—")}</td>
  <td class="px-3 py-2" dir="ltr">${esc(x.path || "—")}</td>
  <td class="px-3 py-2 text-center" dir="ltr">${esc(x.ip || "—")}</td>
</tr>`;
        }).join("");

        return `
<div dir="rtl" style="text-align:right;">
  <div style="display:flex; align-items:center; justify-content:space-between; gap:12px; margin-bottom:12px;">
    <div>
      <div style="font-weight:900; font-size:18px; color:#0f172a;">گزارش رویدادهای امنیتی (AuditEvents)</div>
      <div style="font-size:12px; color:#64748b; margin-top:4px;">تعداد رکورد: ${total}</div>
    </div>

    <div style="display:flex; gap:8px; flex-wrap:wrap;">
      <button type="button" id="btnAuditPrint"
        style="padding:8px 12px; border-radius:10px; background:#0ea5e9; color:white; font-weight:800; border:none; cursor:pointer;">
        چاپ
      </button>
      <button type="button" id="btnAuditCsv"
        style="padding:8px 12px; border-radius:10px; background:#10b981; color:white; font-weight:800; border:none; cursor:pointer;">
        خروجی CSV
      </button>
      <button type="button" id="btnAuditClose"
        style="padding:8px 12px; border-radius:10px; background:#e2e8f0; color:#0f172a; font-weight:800; border:none; cursor:pointer;">
        بستن
      </button>
    </div>
  </div>

  <div style="border:1px solid #e2e8f0; border-radius:14px; overflow:hidden;">
    <div style="max-height:60vh; overflow:auto; background:#fff;">
      <table style="width:100%; border-collapse:collapse; font-size:13px;">
        <thead style="position:sticky; top:0; background:#f8fafc; border-bottom:1px solid #e2e8f0;">
          <tr>
            <th style="padding:10px 12px; text-align:center; color:#334155;">#</th>
            <th style="padding:10px 12px; text-align:right; color:#334155;">تاریخ</th>
            <th style="padding:10px 12px; text-align:right; color:#334155;">کاربر</th>
            <th style="padding:10px 12px; text-align:right; color:#334155;">نقش</th>
            <th style="padding:10px 12px; text-align:right; color:#334155;">Action</th>
            <th style="padding:10px 12px; text-align:center; color:#334155;">Method</th>
            <th style="padding:10px 12px; text-align:left; color:#334155;" dir="ltr">Path</th>
            <th style="padding:10px 12px; text-align:center; color:#334155;" dir="ltr">IP</th>
          </tr>
        </thead>
        <tbody>
          ${rows || `<tr><td colspan="8" style="padding:18px; text-align:center; color:#64748b;">داده‌ای برای نمایش وجود ندارد.</td></tr>`}
        </tbody>
      </table>
    </div>
  </div>
</div>`;
    }

    function openPrintWindow(items) {
        const now = new Date().toLocaleString("fa-IR");
        const rows = items.map((x, i) => `
<tr>
  <td>${items.length - i}</td>
  <td>${esc(x.atShamsi || "—")}</td>
  <td>${esc(x.userName || "—")}</td>
  <td>${esc(x.role || "—")}</td>
  <td>${esc(x.action || "—")}</td>
  <td>${esc(x.method || "—")}</td>
  <td dir="ltr">${esc(x.path || "—")}</td>
  <td dir="ltr">${esc(x.ip || "—")}</td>
</tr>`).join("");

        const html = `
<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8"/>
<title>AuditEvents Report</title>
<style>
  body { font-family: Tahoma, Arial; margin: 24px; color:#0f172a; }
  h1 { margin:0 0 6px 0; font-size:18px; }
  .meta { color:#64748b; font-size:12px; margin-bottom:16px; }
  table { width:100%; border-collapse:collapse; font-size:12px; }
  th, td { border:1px solid #e2e8f0; padding:8px; }
  th { background:#f8fafc; }
</style>
</head>
<body>
  <h1>گزارش رویدادهای امنیتی (AuditEvents)</h1>
  <div class="meta">تاریخ چاپ: ${esc(now)} | تعداد رکورد: ${items.length}</div>
  <table>
    <thead>
      <tr>
        <th>#</th><th>تاریخ</th><th>کاربر</th><th>نقش</th><th>Action</th><th>Method</th><th dir="ltr">Path</th><th dir="ltr">IP</th>
      </tr>
    </thead>
    <tbody>${rows}</tbody>
  </table>
  <script>window.onload = () => window.print();</script>
</body>
</html>`;

        const w = window.open("", "_blank");
        w.document.open();
        w.document.write(html);
        w.document.close();
    }

    function exportCsv(items) {
        const header = ["Id", "AtUtc", "AtShamsi", "UserName", "Role", "Action", "Method", "Path", "Ip"]
            .map(toCsvValue).join(",");

        const rows = [header];

        for (const x of items) {
            rows.push([
                x.id, x.atUtc, x.atShamsi, x.userName, x.role, x.action, x.method, x.path, x.ip
            ].map(toCsvValue).join(","));
        }

        downloadCsv("audit-events.csv", rows);
    }

    document.addEventListener("DOMContentLoaded", function () {
        const btn = document.getElementById("btnAuditReport");
        if (!btn) return;

        btn.addEventListener("click", async function () {
            Swal.fire({
                title: "در حال دریافت گزارش...",
                allowOutsideClick: false,
                showConfirmButton: false,
                didOpen: () => Swal.showLoading()
            });

            try {
                const items = await fetchAudit();

                Swal.fire({
                    html: buildReportHtml(items),
                    width: 1100,
                    showConfirmButton: false,
                    allowOutsideClick: false,
                    didOpen: () => {
                        const closeBtn = document.getElementById("btnAuditClose");
                        const printBtn = document.getElementById("btnAuditPrint");
                        const csvBtn = document.getElementById("btnAuditCsv");

                        if (closeBtn) closeBtn.onclick = () => Swal.close();
                        if (printBtn) printBtn.onclick = () => openPrintWindow(items);
                        if (csvBtn) csvBtn.onclick = () => exportCsv(items);
                    }
                });

            } catch (e) {
                Swal.fire({
                    icon: "error",
                    title: "خطا",
                    text: e && e.message ? e.message : "خطا در گزارش"
                });
            }
        });
    });
})();

//(function () {
//    function toCsvValue(v) {
//        if (v === null || v === undefined) return "";
//        const s = String(v).replace(/"/g, '""');
//        return `"${s}"`;
//    }

//    function downloadCsv(filename, rows) {
//        const csv = rows.join("\n");
//        const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
//        const url = URL.createObjectURL(blob);
//        const a = document.createElement("a");
//        a.href = url;
//        a.download = filename;
//        document.body.appendChild(a);
//        a.click();
//        document.body.removeChild(a);
//        URL.revokeObjectURL(url);
//    }

//    async function fetchData() {
//        const res = await fetch("/Security/AuditEventsReportData", {
//            method: "GET",
//            credentials: "same-origin",
//            headers: { "X-Requested-With": "XMLHttpRequest" }
//        });

//        const data = await res.json().catch(() => null);
//        if (!res.ok || !data || data.ok !== true) {
//            throw new Error((data && data.message) ? data.message : "خطا در دریافت داده‌ها");
//        }
//        return data.items || [];
//    }

//    document.addEventListener("DOMContentLoaded", function () {
//        const btn = document.getElementById("btnExportAudit");
//        const status = document.getElementById("auditReportStatus");
//        if (!btn) return;

//        btn.addEventListener("click", async function () {
//            Swal.fire({
//                title: "در حال آماده‌سازی گزارش...",
//                allowOutsideClick: false,
//                showConfirmButton: false,
//                didOpen: () => Swal.showLoading()
//            });

//            try {
//                const items = await fetchData();
//                if (status) status.textContent = `تعداد رکورد: ${items.length}`;

//                const header = ["Id", "AtShamsi", "UserName", "Role", "Action", "Method", "Path", "Ip"]
//                    .map(toCsvValue).join(",");

//                const rows = [header];

//                for (const x of items) {
//                    rows.push([
//                        x.id, x.atShamsi, x.userName, x.role, x.action, x.method, x.path, x.ip
//                    ].map(toCsvValue).join(","));
//                }

//                Swal.close();
//                downloadCsv("audit-events.csv", rows);

//                Swal.fire({
//                    icon: "success",
//                    title: "انجام شد",
//                    text: "خروجی CSV آماده و دانلود شد.",
//                    timer: 1400,
//                    showConfirmButton: false
//                });
//            } catch (e) {
//                Swal.fire({
//                    icon: "error",
//                    title: "خطا",
//                    text: e && e.message ? e.message : "خطا در گزارش"
//                });
//            }
//        });
//    });
//})();

//(function () {
//    function toCsvValue(v) {
//        if (v === null || v === undefined) return "";
//        const s = String(v).replace(/"/g, '""');
//        return `"${s}"`;
//    }

//    function downloadCsv(filename, rows) {
//        const csv = rows.join("\n");
//        const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
//        const url = URL.createObjectURL(blob);
//        const a = document.createElement("a");
//        a.href = url;
//        a.download = filename;
//        document.body.appendChild(a);
//        a.click();
//        document.body.removeChild(a);
//        URL.revokeObjectURL(url);
//    }

//    async function fetchData() {
//        const res = await fetch("/Security/AuditEventsReportData", {
//            method: "GET",
//            credentials: "same-origin",
//            headers: { "X-Requested-With": "XMLHttpRequest" }
//        });
//        const data = await res.json().catch(() => null);
//        if (!res.ok || !data || data.ok !== true) {
//            throw new Error((data && data.message) ? data.message : "خطا در دریافت داده‌ها");
//        }
//        return data.items || [];
//    }

//    document.addEventListener("DOMContentLoaded", function () {
//        const btn = document.getElementById("btnExportAudit");
//        const status = document.getElementById("auditReportStatus");
//        if (!btn) return;

//        btn.addEventListener("click", async function () {
//            Swal.fire({
//                title: "در حال آماده‌سازی گزارش...",
//                allowOutsideClick: false,
//                showConfirmButton: false,
//                didOpen: () => Swal.showLoading()
//            });

//            try {
//                const items = await fetchData();
//                status.textContent = `تعداد رکورد: ${items.length}`;

//                const header = [
//                    "Id", "AtShamsi", "UserName", "Role", "Action", "Method", "Path", "Ip"
//                ].map(toCsvValue).join(",");

//                const rows = [header];

//                for (const x of items) {
//                    rows.push([
//                        x.id, x.atShamsi, x.userName, x.role, x.action, x.method, x.path, x.ip
//                    ].map(toCsvValue).join(","));
//                }

//                Swal.close();
//                downloadCsv("audit-events.csv", rows);

//                Swal.fire({
//                    icon: "success",
//                    title: "انجام شد",
//                    text: "خروجی CSV آماده و دانلود شد.",
//                    timer: 1400,
//                    showConfirmButton: false
//                });
//            } catch (e) {
//                Swal.fire({
//                    icon: "error",
//                    title: "خطا",
//                    text: e && e.message ? e.message : "خطا در گزارش"
//                });
//            }
//        });
//    });
//})();
