// =============================================================
// File: SessionDetails.printWithSwal.js
// Project: Attendance-Student
// Description: Session Attendance Report
// =============================================================

(function () {

    "use strict";

    // =========================================================
    // 1. CONFIGURATION
    // =========================================================

    const wait = (ms) => new Promise(resolve => setTimeout(resolve, ms));

    let isPrinting = false;


    // =========================================================
    // 2. HTML ENCODING
    // =========================================================

    function escapeHtml(value) {

        const element = document.createElement('div');

        element.textContent = String(value ?? '');

        return element.innerHTML;
    }


    // =========================================================
    // 3. GET REGISTERED SESSION TITLE
    // =========================================================

    function getSessionTitle() {

        const button = document.getElementById(
            'btnPrintSessionDetails'
        );

        if (!button) {

            return 'گزارش حضور و غیاب';
        }

        const sessionTitle = (
            button.dataset.sessionTitle || ''
        ).trim();

        const sessionId = (
            button.dataset.sessionId || ''
        ).trim();

        if (sessionTitle) {

            return sessionTitle;
        }

        if (sessionId) {

            return `گزارش جلسه ${sessionId}`;
        }

        return 'گزارش حضور و غیاب';
    }


    // =========================================================
    // 4. EXTRACT REAL ATTENDANCE STATUS
    // =========================================================

    function extractRealStatus(cell) {

        if (!cell) {

            return '—';
        }

        const select = cell.querySelector('select');

        if (select && select.selectedIndex >= 0) {

            return select.options[
                select.selectedIndex
            ].text.trim();
        }

        return cell.innerText.trim() || '—';
    }


    // =========================================================
    // 5. CREATE ATTENDANCE STATUS CELL
    // =========================================================

    function createStatusCell(text) {

        const td = document.createElement('td');

        td.textContent = text;

        td.style.textAlign = 'center';
        td.style.fontWeight = '600';
        td.style.border = '1px solid #ddd';

        const normalizedText = String(text || '')
            .trim()
            .toLowerCase();

        // Present
        if (normalizedText.includes('حاضر')) {

            td.style.color = 'green';
        }

        // Unexcused absence
        else if (
            normalizedText.includes('غیبت غیرموجه')
        ) {

            td.style.color = '#b91c1c';
        }

        // Excused absence
        else if (
            normalizedText.includes('غیبت موجه')
        ) {

            td.style.color = '#2563eb';
        }

        // Compatibility with previous status labels
        else if (
            normalizedText.includes('غایب') ||
            normalizedText.includes('غیبت')
        ) {

            td.style.color = '#b91c1c';
        }

        // Late
        else if (
            normalizedText.includes('تأخیر') ||
            normalizedText.includes('تاخیر')
        ) {

            td.style.color = '#d97706';
        }

        else {

            td.style.color = '#64748b';
        }

        return td;
    }


    // =========================================================
    // 6. CREATE LATE MINUTES CELL
    // =========================================================

    function createLateMinutesCell(statusText, row) {

        const td = document.createElement('td');

        td.style.textAlign = 'center';
        td.style.border = '1px solid #ddd';

        const isLate =
            statusText.includes('تأخیر') ||
            statusText.includes('تاخیر');

        if (!isLate) {

            td.textContent = '—';

            return td;
        }

        const input = row.querySelector(
            'input.late-minutes'
        );

        const value = input?.value?.trim();

        const minutes = Number(value);

        td.textContent =
            value &&
                Number.isInteger(minutes) &&
                minutes >= 0
                ? value
                : '—';

        return td;
    }


    // =========================================================
    // 7. WAIT FOR PRINT RESOURCES
    // =========================================================

    async function waitForPrintResources(printWindow) {

        const printDocument = printWindow.document;

        const images = Array.from(
            printDocument.images
        );

        const imagePromises = images.map(image => {

            if (image.complete) {

                return Promise.resolve();
            }

            return new Promise(resolve => {

                image.addEventListener(
                    'load',
                    resolve,
                    { once: true }
                );

                image.addEventListener(
                    'error',
                    resolve,
                    { once: true }
                );

                // Prevent a race if the image finished
                // loading before listeners were attached.
                if (image.complete) {

                    resolve();
                }
            });
        });

        const fontPromise = printDocument.fonts
            ? printDocument.fonts.ready.catch(() => { })
            : Promise.resolve();

        // Maximum waiting time: 8 seconds.
        await Promise.race([

            Promise.all([
                ...imagePromises,
                fontPromise
            ]),

            wait(8000)
        ]);
    }


    // =========================================================
    // 8. MAIN PRINT FUNCTION
    // =========================================================

    window.printSessionDetailsWithSwal = async function () {

        if (isPrinting) {

            return;
        }

        isPrinting = true;

        let printWindow = null;

        try {

            // =================================================
            // 8.1. FIND SESSION TABLE
            // =================================================

            const tbody = document.getElementById(
                'session-details-table-body'
            );

            if (!tbody) {

                await Swal.fire({

                    icon: 'error',

                    title: 'خطا در گزارش‌گیری',

                    text: 'جدول اطلاعات جلسه یافت نشد.',

                    confirmButtonText: 'تأیید'
                });

                return;
            }


            // =================================================
            // 8.2. GET VALID ATTENDANCE ROWS
            // =================================================

            const rows = Array.from(tbody.rows)
                .filter(row =>

                    row.hasAttribute('data-record-id') &&

                    !row.querySelector('td[colspan]') &&

                    row.cells.length >= 7
                );

            if (!rows.length) {

                await Swal.fire({

                    icon: 'warning',

                    title: 'اطلاعاتی برای گزارش وجود ندارد',

                    text: 'هیچ دانش‌آموزی در این جلسه ثبت نشده است.',

                    confirmButtonText: 'تأیید'
                });

                return;
            }


            // =================================================
            // 8.3. GET AUTOMATIC SESSION TITLE
            // =================================================

            const sessionName = getSessionTitle();

            const safeSessionName = escapeHtml(
                sessionName
            );


            // =================================================
            // 8.4. OPEN PRINT WINDOW
            // Must be opened before asynchronous operations.
            // =================================================

            printWindow = window.open(

                '',

                '_blank',

                'width=1200,height=900'
            );

            if (!printWindow || printWindow.closed) {

                await Swal.fire({

                    icon: 'warning',

                    title: 'پنجره گزارش باز نشد',

                    text:
                        'لطفاً اجازه باز شدن پنجره‌های جدید ' +
                        'را برای سامانه فعال کنید.',

                    confirmButtonText: 'تأیید'
                });

                return;
            }


            // =================================================
            // 8.5. SHOW LOADING
            // =================================================

            Swal.fire({

                title: 'در حال آماده‌سازی گزارش...',

                text: 'لطفاً چند لحظه منتظر بمانید.',

                allowOutsideClick: false,

                allowEscapeKey: false,

                showConfirmButton: false,

                didOpen: () => Swal.showLoading()
            });


            // =================================================
            // 8.6. CREATE REPORT TABLE
            // =================================================

            const table = document.createElement('table');

            table.style.width = '100%';

            table.style.borderCollapse = 'collapse';

            table.style.fontSize = '13px';


            // =================================================
            // 8.7. CREATE TABLE HEADER
            // =================================================

            const thead = document.createElement('thead');

            const headerRow = document.createElement('tr');

            [

                'تصویر',

                'نام و نام خانوادگی',

                'پایه تحصیلی',

                'نام مدرسه',

                'وضعیت حضور',

                'مدت تأخیر (دقیقه)'

            ].forEach(title => {

                const th = document.createElement('th');

                th.textContent = title;

                th.style.border = '1px solid #ddd';

                th.style.padding = '6px';

                th.style.background = '#f1f5f9';

                headerRow.appendChild(th);
            });

            thead.appendChild(headerRow);

            table.appendChild(thead);


            // =================================================
            // 8.8. CREATE TABLE BODY
            // =================================================

            const tbodyNew = document.createElement('tbody');

            rows.forEach(row => {

                const cells = row.cells;

                const tr = document.createElement('tr');


                // ---------------------------------------------
                // Student Photo
                // ---------------------------------------------

                const imgTd = document.createElement('td');

                imgTd.style.border = '1px solid #ddd';

                imgTd.style.textAlign = 'center';

                const img = cells[0].querySelector('img');

                if (img) {

                    const clone = document.createElement('img');

                    clone.src = img.src;

                    clone.alt = 'تصویر دانش‌آموز';

                    clone.style.width = '36px';

                    clone.style.height = '36px';

                    clone.style.objectFit = 'cover';

                    imgTd.appendChild(clone);
                }

                tr.appendChild(imgTd);


                // ---------------------------------------------
                // Student Information
                // ---------------------------------------------

                [1, 2, 3].forEach(index => {

                    const td = document.createElement('td');

                    td.textContent =
                        cells[index]?.innerText?.trim() || '—';

                    td.style.border = '1px solid #ddd';

                    td.style.textAlign = 'center';

                    tr.appendChild(td);
                });


                // ---------------------------------------------
                // Attendance Status
                // ---------------------------------------------

                const statusText = extractRealStatus(
                    cells[4]
                );

                tr.appendChild(
                    createStatusCell(statusText)
                );


                // ---------------------------------------------
                // Late Minutes
                // ---------------------------------------------

                tr.appendChild(

                    createLateMinutesCell(
                        statusText,
                        row
                    )
                );

                tbodyNew.appendChild(tr);
            });

            table.appendChild(tbodyNew);


            // =================================================
            // 8.9. PERSIAN PRINT DATE AND TIME
            // =================================================

            const now = new Date();

            const faDate = now.toLocaleDateString(
                'fa-IR'
            );

            const time = now.toLocaleTimeString(

                'fa-IR',

                {
                    hour: '2-digit',
                    minute: '2-digit'
                }
            );


            // =================================================
            // 8.10. GENERATE PRINT HTML
            // =================================================

            const html = `

                <!DOCTYPE html>

                <html lang="fa" dir="rtl">

                <head>

                    <meta charset="utf-8"/>

                    <title>${safeSessionName}</title>

                    <style>

                        @font-face {

                            font-family: 'IRANYekan';

                            src: url('/fonts/IRANSansWeb_Light.woff2')
                                 format('woff2');

                            font-display: swap;
                        }

                        body {

                            font-family:
                                IRANYekan,
                                Tahoma,
                                sans-serif;

                            margin: 20px;

                            direction: rtl;
                        }

                        tr:nth-child(even) {

                            background: #fafafa;
                        }

                        thead {

                            display: table-header-group;
                        }

                        tr {

                            break-inside: avoid;

                            page-break-inside: avoid;
                        }

                        img {

                            vertical-align: middle;
                        }

                        @media print {

                            body {

                                -webkit-print-color-adjust: exact;

                                print-color-adjust: exact;
                            }
                        }

                    </style>

                </head>

                <body>

                    <h2 style="text-align:center">

                        ${safeSessionName}

                    </h2>

                    ${table.outerHTML}

                    <div style="
                        text-align:center;
                        margin-top:12px;
                        font-size:12px;">

                        تاریخ و ساعت چاپ:
                        ${faDate} - ${time}

                    </div>

                </body>

                </html>
            `;


            // =================================================
            // 8.11. WRITE REPORT DOCUMENT
            // =================================================

            printWindow.document.open();

            printWindow.document.write(html);

            printWindow.document.close();


            // =================================================
            // 8.12. WAIT FOR IMAGES AND FONT
            // =================================================

            await waitForPrintResources(
                printWindow
            );

            Swal.close();

            if (printWindow.closed) {

                return;
            }


            // =================================================
            // 8.13. PRINT DOCUMENT
            // =================================================

            printWindow.addEventListener(

                'afterprint',

                function () {

                    if (!printWindow.closed) {

                        printWindow.close();
                    }
                },

                { once: true }
            );

            printWindow.focus();

            printWindow.print();


        } catch (error) {

            Swal.close();

            console.error(
                'SessionDetails Print Error:',
                error
            );

            if (printWindow && !printWindow.closed) {

                printWindow.close();
            }

            await Swal.fire({

                icon: 'error',

                title: 'خطا در آماده‌سازی گزارش',

                text:
                    'امکان آماده‌سازی گزارش جلسه وجود ندارد. ' +
                    'لطفاً مجدداً تلاش کنید.',

                confirmButtonText: 'تأیید'
            });

        } finally {

            isPrinting = false;
        }
    };

})();
// SessionDetails.printWithSwal.js
//(function () {

//    const wait = (ms) => new Promise(r => setTimeout(r, ms));

//    function extractRealStatus(cell) {
//        const select = cell.querySelector('select');
//        if (select && select.selectedIndex >= 0) {
//            return select.options[select.selectedIndex].text.trim();
//        }
//        return cell.innerText.trim();
//    }

//    function createStatusCell(text) {
//        const td = document.createElement('td');
//        td.innerText = text;
//        td.style.textAlign = 'center';
//        td.style.fontWeight = '600';
//        td.style.border = '1px solid #ddd'; // ✅ FIX

//        const lower = text.toLowerCase();
//        if (lower.includes('حاضر')) td.style.color = 'green';
//        else if (lower.includes('غایب')) td.style.color = 'red';
//        else if (lower.includes('تأخیر')) td.style.color = 'orange';

//        return td;
//    }

//    function createLateMinutesCell(statusText, row) {
//        const td = document.createElement('td');
//        td.style.textAlign = 'center';
//        td.style.border = '1px solid #ddd'; // ✅ FIX

//        if (!statusText.includes('تأخیر')) {
//            td.innerText = '—';
//            return td;
//        }

//        const input = row.querySelector('input.late-minutes');
//        const val = input?.value?.trim();

//        td.innerText = val && parseInt(val) >= 0 ? val : '—';
//        return td;
//    }

//    window.printSessionDetailsWithSwal = async function () {

//        //  Loading فقط برای آماده‌سازی اولیه
//        Swal.fire({
//            title: 'در حال آماده‌سازی گزارش...',
//            allowOutsideClick: false,
//            showConfirmButton: false,
//            didOpen: () => Swal.showLoading()
//        });

//        try {
//            const tbody = document.getElementById('session-details-table-body');
//            if (!tbody) {
//                Swal.close();
//                return;
//            }

//            const rows = Array.from(tbody.rows).filter(r => !r.querySelector('td[colspan]'));
//            if (!rows.length) {
//                Swal.close();
//                return;
//            }

//            //  بستن قطعی Loading قبل از Swal بعدی (حل مشکل دکمه تأیید)
//            Swal.close();
//            await wait(50);

//            //  دریافت نام جلسه (بدون Loading)
//            const { value: sessionName } = await Swal.fire({
//                title: 'نام جلسه خود را وارد نمایید.',
//                input: 'text',
//                inputPlaceholder: 'مثلاً جلسه ریاضی',
//                confirmButtonText: 'تأیید',
//                cancelButtonText: 'انصراف',
//                showCancelButton: true,
//                allowOutsideClick: false,
//                inputValidator: v => !v ? 'نام جلسه الزامی است' : null
//            });

//            if (!sessionName) return;

//            // ---------- ساخت جدول ----------
//            const table = document.createElement('table');
//            table.style.width = '100%';
//            table.style.borderCollapse = 'collapse';
//            table.style.fontSize = '13px';

//            const thead = document.createElement('thead');
//            const hr = document.createElement('tr');

//            [
//                'تصویر',
//                'نام و نام خانوادگی',
//                'پایه تحصیلی',
//                'نام مدرسه',
//                'وضعیت حضور',
//                'مدت تأخیر (دقیقه)'
//            ].forEach(t => {
//                const th = document.createElement('th');
//                th.innerText = t;
//                th.style.border = '1px solid #ddd';
//                th.style.padding = '6px';
//                th.style.background = '#f1f5f9';
//                hr.appendChild(th);
//            });

//            thead.appendChild(hr);
//            table.appendChild(thead);

//            const tbodyNew = document.createElement('tbody');

//            rows.forEach(row => {
//                const cells = row.cells;
//                const tr = document.createElement('tr');

//                // تصویر
//                const imgTd = document.createElement('td');
//                imgTd.style.border = '1px solid #ddd';
//                imgTd.style.textAlign = 'center';

//                const img = cells[0].querySelector('img');
//                if (img) {
//                    const clone = img.cloneNode(true);
//                    clone.style.width = '36px';
//                    clone.style.height = '36px';
//                    clone.style.objectFit = 'cover';
//                    imgTd.appendChild(clone);
//                }
//                tr.appendChild(imgTd);

//                // متن‌ها
//                [1, 2, 3].forEach(i => {
//                    const td = document.createElement('td');
//                    td.innerText = cells[i].innerText.trim();
//                    td.style.border = '1px solid #ddd';
//                    td.style.textAlign = 'center';
//                    tr.appendChild(td);
//                });

//                const statusText = extractRealStatus(cells[4]);
//                tr.appendChild(createStatusCell(statusText));
//                tr.appendChild(createLateMinutesCell(statusText, row));

//                tbodyNew.appendChild(tr);
//            });

//            table.appendChild(tbodyNew);

//            // ---------- چاپ ----------
//            const now = new Date();
//            const faDate = now.toLocaleDateString('fa-IR');
//            const time = now.toLocaleTimeString('fa-IR', { hour: '2-digit', minute: '2-digit' });

//            const html = `
//            <html lang="fa" dir="rtl">
//            <head>
//                <meta charset="utf-8"/>
//                <title>${sessionName}</title>
//                <style>
//                       @font-face {
//                            font-family: 'IRANYekan';
//                            src: url('/fonts/IRANSansWeb_Light.woff2') format('truetype');
//                        }
//                    body { font-family: IRANYekan; margin: 20px; }
//                    tr:nth-child(even){ background:#fafafa }
//                </style>
//            </head>
//            <body>
//                <h2 style="text-align:center">${sessionName}</h2>
//                ${table.outerHTML}
//                <div style="text-align:center;margin-top:12px;font-size:12px">
//                    تاریخ و ساعت چاپ: ${faDate} - ${time}
//                </div>
//            </body>
//            </html>`;

//            const w = window.open('', '_blank', 'width=1200,height=900');
//            w.document.write(html);
//            w.document.close();
//            w.focus();
//            w.print();
//            setTimeout(() => w.close(), 1200);

//        } catch (e) {
//            Swal.close();
//            console.error(e);
//        }
//    };
//})();
