(function () {
    const DEFAULT_YEAR_FROM = 1370;
    const DEFAULT_YEAR_TO_OFFSET = 0;

    function pad(n) { return n < 10 ? '0' + n : String(n); }

    function parseShamsiString(sh) {
        if (!sh) return null;
        sh = sh.replace(/[\uFF0F\u2215]/g, '/').trim();
        const m = sh.match(/^(\d{4})[\/\-](\d{1,2})[\/\-](\d{1,2})$/);
        if (!m) return null;
        return { year: parseInt(m[1], 10), month: parseInt(m[2], 10), day: parseInt(m[3], 10) };
    }

    function getCurrentShamsiYear() {
        try {
            const dt = new Date();
            const s = dt.toLocaleDateString('fa-IR-u-nu-latn');
            const digitsMap = { '۰': '0', '۱': '1', '۲': '2', '۳': '3', '۴': '4', '۵': '5', '۶': '6', '۷': '7', '۸': '8', '۹': '9' };
            let latin = '';
            for (let ch of s) latin += (digitsMap[ch] ?? ch);
            const m = latin.match(/^(\d{4})[\/\-]/);
            if (m) return parseInt(m[1], 10);
        } catch (e) { }
        const g = new Date();
        const fallback = g.getFullYear() - 621;
        return fallback;
    }

    function createPickerForInput(input, hiddenYear, hiddenMonth, hiddenDay, opts = {}) {
        if (!input) return null;
        let picker = null;

        function build() {
            if (picker) picker.remove();
            picker = document.createElement('div');
            picker.className = 'sh-datepicker hidden';

            const currentShYear = getCurrentShamsiYear();
            const yearFrom = opts.yearFrom ?? DEFAULT_YEAR_FROM;
            const yearTo = opts.yearTo ?? (currentShYear + DEFAULT_YEAR_TO_OFFSET);

            const selY = document.createElement('select');
            const selM = document.createElement('select');
            const selD = document.createElement('select');

            for (let y = yearTo; y >= yearFrom; y--) {
                const o = document.createElement('option'); o.value = y; o.text = y;
                selY.appendChild(o);
            }

            const months = ['فروردین', 'اردیبهشت', 'خرداد', 'تیر', 'مرداد', 'شهریور', 'مهر', 'آبان', 'آذر', 'دی', 'بهمن', 'اسفند'];
            for (let m = 1; m <= 12; m++) {
                const o = document.createElement('option');
                o.value = m;
                o.text = (m + ' - ' + months[m - 1]);
                selM.appendChild(o);
            }

            for (let d = 1; d <= 31; d++) {
                const o = document.createElement('option'); o.value = d; o.text = pad(d);
                selD.appendChild(o);
            }

            const cur = parseShamsiString(input.value);
            if (cur) {
                if (Array.from(selY.options).some(x => x.value == cur.year)) selY.value = cur.year;
                selM.value = cur.month;
                selD.value = cur.day;
            } else {
                const hy = hiddenYear && hiddenYear.value ? hiddenYear.value : null;
                if (hy && Array.from(selY.options).some(x => x.value == hy)) selY.value = hy;
                if (hiddenMonth && hiddenMonth.value) selM.value = hiddenMonth.value;
                if (hiddenDay && hiddenDay.value) selD.value = hiddenDay.value;
            }

            const rowwrap = document.createElement('div'); rowwrap.className = 'row';
            rowwrap.appendChild(selY);
            rowwrap.appendChild(selM);
            rowwrap.appendChild(selD);

            const actions = document.createElement('div'); actions.className = 'actions';
            const ok = document.createElement('button'); ok.type = 'button'; ok.className = 'btn-ok'; ok.textContent = 'انتخاب';
            const cancel = document.createElement('button'); cancel.type = 'button'; cancel.className = 'btn-cancel'; cancel.textContent = 'انصراف';

            actions.appendChild(cancel);
            actions.appendChild(ok);

            picker.appendChild(rowwrap);
            picker.appendChild(actions);

            document.body.appendChild(picker);

            // 🔻 محاسبه موقعیت: اگر داخل modal بود هم درست کار می‌کند
            const rect = input.getBoundingClientRect();
            const top = rect.bottom + window.scrollY + 8;
            const left = rect.left + window.scrollX;
            picker.style.top = `${top}px`;
            picker.style.left = `${left}px`;
            picker.classList.remove('hidden');

            function closePicker() {
                if (picker) {
                    picker.remove();
                    picker = null;
                    document.removeEventListener('click', onDocClick);
                }
            }

            function onDocClick(e) {
                if (!picker) return;
                if (e.target === input) return;
                if (picker.contains(e.target)) return;
                closePicker();
            }

            cancel.addEventListener('click', function () {
                closePicker();
                input.focus();
            });

            ok.addEventListener('click', function () {
                const y = parseInt(selY.value, 10);
                const m = parseInt(selM.value, 10);
                const d = parseInt(selD.value, 10);

                input.value = `${y}/${pad(m)}/${pad(d)}`;
                if (hiddenYear) hiddenYear.value = y;
                if (hiddenMonth) hiddenMonth.value = m;
                if (hiddenDay) hiddenDay.value = d;

                input.dispatchEvent(new Event('input', { bubbles: true }));
                closePicker();
                input.focus();
            });

            setTimeout(() => document.addEventListener('click', onDocClick), 50);
        }

        function showPicker() {
            if (!picker) build();
            else picker.classList.remove('hidden');
        }

        input.addEventListener('focus', showPicker);
        input.addEventListener('click', function (e) { e.stopPropagation(); showPicker(); });

        input.addEventListener('blur', function () {
            setTimeout(() => {
                const cur = parseShamsiString(input.value);
                if (cur) {
                    if (hiddenYear) hiddenYear.value = cur.year;
                    if (hiddenMonth) hiddenMonth.value = cur.month;
                    if (hiddenDay) hiddenDay.value = cur.day;
                }
            }, 120);
        });

        return {
            destroy: function () { if (picker) picker.remove(); }
        };
    }

    // =====================================================
    // ✅ (A) Auto init for normal pages (like your current)
    // =====================================================
    document.addEventListener('DOMContentLoaded', function () {
        const birthInput = document.querySelector('input[name="BirthDateShamsi"], input[id="BirthDateShamsi"], input[asp-for="BirthDateShamsi"]');
        const entryInput = document.querySelector('input[name="EntryDateShamsi"], input[id="EntryDateShamsi"], input[asp-for="EntryDateShamsi"]');

        const hBirthY = document.getElementById('BirthYear');
        const hBirthM = document.getElementById('BirthMonth');
        const hBirthD = document.getElementById('BirthDay');

        const hEntryY = document.getElementById('EntryYear');
        const hEntryM = document.getElementById('EntryMonth');
        const hEntryD = document.getElementById('EntryDay');

        if (birthInput) createPickerForInput(birthInput, hBirthY, hBirthM, hBirthD, { yearFrom: 1370, yearTo: 1410 });
        if (entryInput) createPickerForInput(entryInput, hEntryY, hEntryM, hEntryD, { yearFrom: 1370, yearTo: 1410 });
    });

    // =====================================================
    // ✅ (B) Dynamic init for SWAL / dynamically created inputs
    // =====================================================
    window.initShamsiPicker = function (input, opts = {}) {
        if (!input) return null;

        // جلوگیری از دوبار bind شدن
        if (input.__shamsiPickerAttached) return null;
        input.__shamsiPickerAttached = true;

        // برای حالت گزارش (Hidden fields نداریم)
        return createPickerForInput(input, null, null, null, opts);
    };

})();

//(function () {

//    function pad(n) { return n < 10 ? '0' + n : String(n); }

//    function parseShamsiString(sh) {
//        if (!sh) return null;
//        sh = sh.replace(/[\uFF0F\u2215]/g, '/').trim();
//        const m = sh.match(/^(\d{4})[\/\-](\d{1,2})[\/\-](\d{1,2})$/);
//        if (!m) return null;
//        return {
//            year: parseInt(m[1], 10),
//            month: parseInt(m[2], 10),
//            day: parseInt(m[3], 10)
//        };
//    }

//    function createPickerForInput(input, hiddenYear, hiddenMonth, hiddenDay) {
//        if (!input) return;

//        let picker = null;

//        function build() {
//            if (picker) picker.remove();

//            picker = document.createElement('div');
//            picker.className = 'sh-datepicker';

//            const years = document.createElement('select');
//            for (let y = 1460; y >= 1360; y--) {
//                years.innerHTML += `<option value="${y}">${y}</option>`;
//            }

//            const months = document.createElement('select');
//            for (let m = 1; m <= 12; m++) {
//                months.innerHTML += `<option value="${m}">${pad(m)}</option>`;
//            }

//            const days = document.createElement('select');
//            for (let d = 1; d <= 31; d++) {
//                days.innerHTML += `<option value="${d}">${pad(d)}</option>`;
//            }

//            const row = document.createElement('div');
//            row.className = 'row';
//            row.append(years, months, days);

//            const actions = document.createElement('div');
//            actions.className = 'actions';

//            const ok = document.createElement('button');
//            ok.className = 'btn-ok';
//            ok.textContent = 'انتخاب';

//            const cancel = document.createElement('button');
//            cancel.className = 'btn-cancel';
//            cancel.textContent = 'انصراف';

//            ok.onclick = () => {
//                input.value = `${years.value}/${pad(months.value)}/${pad(days.value)}`;
//                if (hiddenYear) hiddenYear.value = years.value;
//                if (hiddenMonth) hiddenMonth.value = months.value;
//                if (hiddenDay) hiddenDay.value = days.value;
//                picker.remove();
//            };

//            cancel.onclick = () => picker.remove();

//            actions.append(cancel, ok);
//            picker.append(row, actions);
//            document.body.appendChild(picker);

//            const r = input.getBoundingClientRect();
//            picker.style.top = (r.bottom + window.scrollY + 5) + 'px';
//            picker.style.left = r.left + 'px';
//        }

//        input.addEventListener('focus', build);
//        input.addEventListener('click', build);
//    }

//    // 👇 در دسترس کل پروژه
//    window.attachShamsiDatePicker = createPickerForInput;

//})();
