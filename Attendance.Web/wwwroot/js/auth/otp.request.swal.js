(function () {
    function getAntiForgeryToken() {
        const el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    function toUrlEncoded(formData) {
        return new URLSearchParams(formData);
    }

    async function postForm(url, formData) {
        const token = getAntiForgeryToken();

        const res = await fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'X-Requested-With': 'XMLHttpRequest',
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                ...(token ? { 'RequestVerificationToken': token } : {})
            },
            body: toUrlEncoded(formData)
        });

        const data = await res.json().catch(() => null);

        if (!res.ok) {
            const msg = (data && (data.message || data.Message)) ? (data.message || data.Message) : `خطای سرور (${res.status})`;
            throw new Error(msg);
        }
        return data;
    }

    function showStep(html, isLoading = true) {
        Swal.fire({
            title: 'ورود پیامکی',
            html,
            allowOutsideClick: false,
            allowEscapeKey: false,
            showConfirmButton: false,
            didOpen: () => { if (isLoading) Swal.showLoading(); }
        });
    }

    function buildVerifyUrl(phoneNumber, returnUrl) {
        const u = new URL('/Account/OtpVerify', window.location.origin);
        if (phoneNumber) u.searchParams.set('phoneNumber', phoneNumber);
        if (returnUrl) u.searchParams.set('returnUrl', returnUrl);
        return u.toString();
    }

    document.addEventListener('DOMContentLoaded', function () {
        const form = document.getElementById('otpForm');
        if (!form) return;

        form.addEventListener('submit', async function (e) {
            e.preventDefault();

            if (typeof Swal === "undefined") {
                alert("SweetAlert2 لود نشده است.");
                return;
            }

            const fd = new FormData(form);

            // ورودی‌ها (اسم فیلدها باید با input های View یکی باشد)
            const phone = (fd.get('phoneNumber') || fd.get('PhoneNumber') || '').toString().trim();
            const returnUrl = (fd.get('returnUrl') || fd.get('ReturnUrl') || '').toString().trim();

            if (!phone) {
                Swal.fire({ icon: 'error', title: 'خطا', text: 'شماره موبایل را وارد کنید.' });
                return;
            }

            // مرحله 1
            showStep('<div style="text-align:right; direction:rtl;">در حال بررسی شماره موبایل…</div>');

            try {
                // مرحله 2
                showStep('<div style="text-align:right; direction:rtl;">در حال ارسال کد تایید…</div>');

                const data = await postForm('/Account/OtpRequestAjax', fd);

                if (!data || data.ok !== true) {
                    const msg = (data && (data.message || data.Message)) ? (data.message || data.Message) : 'خطا در انجام عملیات';
                    Swal.fire({ icon: 'error', title: 'ناموفق', text: msg });
                    return;
                }

                // مرحله 3
                Swal.fire({
                    icon: 'success',
                    title: 'ارسال شد',
                    text: data.message || 'کد تایید ارسال شد.',
                    timer: 1200,
                    showConfirmButton: false,
                    allowOutsideClick: false
                }).then(() => {
                    const nextUrl = data.nextUrl || data.nextURL || '';
                    if (nextUrl) {
                        window.location.href = nextUrl;
                        return;
                    }

                    // fallback اگر nextUrl نیامد
                    window.location.href = buildVerifyUrl(phone, returnUrl);
                });

            } catch (err) {
                Swal.fire({
                    icon: 'error',
                    title: 'خطا',
                    text: err && err.message ? err.message : 'خطا در ارسال کد'
                });
            }
        });
    });
})();

//(function () {
//    function getAntiForgeryToken() {
//        const el = document.querySelector('input[name="__RequestVerificationToken"]');
//        return el ? el.value : '';
//    }

//    async function postForm(url, formData) {
//        const res = await fetch(url, {
//            method: 'POST',
//            credentials: 'same-origin',
//            headers: {
//                'X-Requested-With': 'XMLHttpRequest'
//            },
//            body: formData
//        });

//        // اگر اکشن Json برگرداند:
//        const data = await res.json().catch(() => null);
//        if (!res.ok) {
//            const msg = (data && data.message) ? data.message : `خطای سرور (${res.status})`;
//            throw new Error(msg);
//        }
//        return data;
//    }

//    function showStep(html, isLoading = true) {
//        Swal.fire({
//            title: 'ورود پیامکی',
//            html,
//            allowOutsideClick: false,
//            allowEscapeKey: false,
//            showConfirmButton: false,
//            didOpen: () => {
//                if (isLoading) Swal.showLoading();
//            }
//        });
//    }

//    document.addEventListener('DOMContentLoaded', function () {
//        const form = document.getElementById('otpForm');
//        if (!form) return;

//        form.addEventListener('submit', async function (e) {
//            e.preventDefault();

//            const fd = new FormData(form);
//            // اگر توکن در فرم هست خودش می‌ره، ولی برای اطمینان:
//            const token = getAntiForgeryToken();
//            if (token && !fd.has('__RequestVerificationToken')) fd.append('__RequestVerificationToken', token);

//            const phone = (fd.get('phoneNumber') || '').toString().trim();
//            if (!phone) {
//                Swal.fire({ icon: 'error', title: 'خطا', text: 'شماره موبایل را وارد کنید.' });
//                return;
//            }

//            // مرحله 1: شروع
//            showStep('<div style="text-align:right; direction:rtl;">در حال بررسی اطلاعات…</div>');

//            try {
//                // مرحله 2: ارسال درخواست به سرور
//                showStep('<div style="text-align:right; direction:rtl;">در حال آماده‌سازی و ارسال کد…</div>');

//                const data = await postForm('/Account/OtpRequestAjax', fd);

//                if (!data || data.ok !== true) {
//                    const msg = (data && data.message) ? data.message : 'خطا در انجام عملیات';
//                    Swal.fire({ icon: 'error', title: 'ناموفق', text: msg });
//                    return;
//                }

//                // مرحله 3: موفق
//                Swal.fire({
//                    icon: 'success',
//                    title: 'موفق',
//                    text: data.message || 'کد ارسال شد.',
//                    timer: 1400,
//                    showConfirmButton: false,
//                    allowOutsideClick: false
//                }).then(() => {
//                    if (data.nextUrl) window.location.href = data.nextUrl;
//                });

//            } catch (err) {
//                Swal.fire({
//                    icon: 'error',
//                    title: 'خطا',
//                    text: err && err.message ? err.message : 'خطا در ارسال کد'
//                });
//            }
//        });
//    });
//})();
