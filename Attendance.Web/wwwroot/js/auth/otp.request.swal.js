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
            title: 'ورود پیامکی به سیستم',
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
                Swal.fire({
                    icon: 'error',
                    title: 'خطا',
                    text: 'شماره موبایل خود را وارد کنید.',
                    allowOutsideClick: false,
                    allowEscapeKey: true,
                    reverseButtons: false,
                    buttonsStyling: false,
                    confirmButtonText: 'قبول و بازگشت',
                    customClass: {
                        actions: "flex gap-2 justify-center mt-5",
                        confirmButton: "px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
                    },
                });
                return;
            }

            // مرحله 1
            showStep('<div style="text-align:right; direction:rtl;">در حال بررسی شماره موبایل…</div>');

            try {
                // مرحله 2
                showStep('<div style="text-align:right; direction:rtl;">در حال ارسال کد تایید…</div>');

                const data = await postForm('/Account/OtpRequestAjax', fd);

                if (!data || data.ok !== true) {
                    const msg = (data && (data.message || data.Message)) ? (data.message || data.Message) : 'خطا در انجام عملیات و ارسال کد تأیید از سرور';
                    Swal.fire({ icon: 'error', title: 'عملیات ناموفق', text: msg });
                    return;
                }

                // مرحله 3
                Swal.fire({
                    icon: 'success',
                    title: 'عملیات موفق',
                    text: data.message || 'کد تایید برای شما ارسال شد.',
                    timer: 1800,
                    allowOutsideClick: false,
                    animation: true,
                    allowEscapeKey: true,
                    showCancelButton: false,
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
