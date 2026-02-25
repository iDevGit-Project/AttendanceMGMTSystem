(function () {
    let page = 1;
    let pageSize = 200;
    let total = 0;

    const $ = (id) => document.getElementById(id);

    function toQuery(params) {
        const usp = new URLSearchParams();
        Object.keys(params).forEach(k => {
            const v = params[k];
            if (v !== null && v !== undefined && v !== "") usp.append(k, v);
        });
        return usp.toString();
    }

    function containsQ(item, q) {
        if (!q) return true;
        q = q.toLowerCase();
        const s = [
            item.userName, item.role, item.action, item.method, item.path, item.ip, item.atShamsi
        ].filter(Boolean).join(" ").toLowerCase();
        return s.includes(q);
    }

    async function fetchJson(url) {
        const res = await fetch(url, { credentials: "same-origin" });
        const data = await res.json().catch(() => null);
        if (!res.ok || !data || data.ok !== true) {
            const msg = (data && data.message) ? data.message : `خطای سرور (${res.status})`;
            throw new Error(msg);
        }
        return data;
    }

    function renderRows(items) {
        const tbody = $("rows");
        tbody.innerHTML = "";

        items.forEach(x => {
            const tr = document.createElement("tr");
            tr.innerHTML = `
                <td class="p-3 whitespace-nowrap">${x.id}</td>
                <td class="p-3 whitespace-nowrap">${x.atShamsi || "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.userName ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.role ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.action ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.method ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.path ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">${x.ip ?? "—"}</td>
                <td class="p-3 whitespace-nowrap">
                    <button class="px-3 py-1 rounded bg-slate-100 hover:bg-slate-200 transition font-bold text-slate-800"
                            data-id="${x.id}">
                        نمایش
                    </button>
                </td>
            `;
            tbody.appendChild(tr);
        });

        // bind detail buttons
        tbody.querySelectorAll("button[data-id]").forEach(btn => {
            btn.addEventListener("click", async () => {
                const id = btn.getAttribute("data-id");
                await showDetail(id);
            });
        });
    }

    async function showDetail(id) {
        try {
            Swal.fire({
                title: "در حال دریافت جزئیات...",
                allowOutsideClick: false,
                showConfirmButton: false,
                didOpen: () => Swal.showLoading()
            });

            const data = await fetchJson(`/Security/AuditReportData?id=${encodeURIComponent(id)}`);
            const a = data.payload.audit;

            const html = `
                <div style="direction:rtl; text-align:right; font-size:14px; line-height:1.9;">
                    <div><b>ID:</b> ${a.id}</div>
                    <div><b>User:</b> ${a.userName ?? "—"} (${a.role ?? "—"})</div>
                    <div><b>Category:</b> ${a.category ?? "—"}</div>
                    <div><b>Action:</b> ${a.action ?? "—"}</div>
                    <div><b>Method:</b> ${a.method ?? "—"}</div>
                    <div><b>Path:</b> ${a.path ?? "—"}</div>
                    <div><b>IP:</b> ${a.ip ?? "—"}</div>
                    <div><b>AtShamsi:</b> ${a.atShamsi ?? "—"}</div>
                    <div style="margin-top:8px;"><b>UserAgent:</b><br>${(a.userAgent ?? "—")}</div>
                    ${a.data ? `<div style="margin-top:8px;"><b>Data:</b><pre style="white-space:pre-wrap;background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:10px;">${a.data}</pre></div>` : ""}
                </div>
            `;

            Swal.fire({
                icon: "info",
                title: "جزئیات رویداد",
                html,
                width: 900,
                confirmButtonText: "بستن",
                allowOutsideClick: true
            });
        } catch (e) {
            Swal.fire({ icon: "error", title: "خطا", text: e.message || "خطا در دریافت جزئیات" });
        }
    }

    async function load() {
        const fromUtc = $("fromUtc").value;
        const toUtc = $("toUtc").value;
        const q = ($("q").value || "").trim();

        const qs = toQuery({ fromUtc, toUtc, page, pageSize });
        const endpoint = `/Security/AuditEventsReportData?${qs}`;

        try {
            $("pageNo").textContent = String(page);
            $("meta").textContent = "در حال دریافت اطلاعات...";
            Swal.fire({ title: "در حال دریافت گزارش...", allowOutsideClick: false, showConfirmButton: false, didOpen: () => Swal.showLoading() });

            const data = await fetchJson(endpoint);
            total = data.total ?? 0;

            // فیلتر سمت کلاینت فقط برای q
            const items = (data.items || []).filter(x => containsQ(x, q));

            renderRows(items);

            $("meta").textContent = `تعداد کل رکوردها: ${total} | نمایش: ${items.length}`;
            Swal.close();
        } catch (e) {
            Swal.fire({ icon: "error", title: "خطا", text: e.message || "خطا در دریافت گزارش" });
            $("meta").textContent = "خطا در دریافت اطلاعات";
        }
    }

    document.addEventListener("DOMContentLoaded", function () {
        const btnLoad = $("btnLoad");
        const btnPrint = $("btnPrint");
        const prev = $("prevPage");
        const next = $("nextPage");

        btnLoad.addEventListener("click", () => { page = 1; load(); });
        prev.addEventListener("click", () => { if (page > 1) { page--; load(); } });
        next.addEventListener("click", () => { page++; load(); });

        btnPrint.addEventListener("click", () => window.print());

        // auto load first time
        load();
    });
})();
