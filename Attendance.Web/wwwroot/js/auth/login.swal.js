(function () {
    document.addEventListener("DOMContentLoaded", function () {
        const el = document.getElementById("loginNotify");
        if (!el) return;

        const type = (el.dataset.type || "info").toLowerCase();
        const message = el.dataset.message || "";
        const redirect = el.dataset.redirect || "";

        const icon = type === "success" ? "success" : (type === "error" ? "error" : "info");

        // اگر موفق بود => تایم‌دار و بعد انتقال
        if (type === "success") {
            Swal.fire({
                icon,
                title: "خوش آمدید...",
                text: message,
                timer: 1800,
                timerProgressBar: true,
                showConfirmButton: false,
                allowOutsideClick: false,
                allowEscapeKey: false,
                didClose: () => {
                    if (redirect) window.location.href = redirect;
                    else window.location.href = "/";
                }
            });
            return;
        }

        // خطا => دکمه تأیید، در همان صفحه می‌ماند
        Swal.fire({
            icon,
            title: "خطا",
            text: message || "عملیات ورود ناموفق بود.",
            confirmButtonText: "متوجه شدم",
            allowOutsideClick: false,
            animation: true,
            allowEscapeKey: true,
            showCancelButton: false,
            buttonsStyling: false,
            confirmButtonText: 'قبول و بازگشت',
            customClass: {
                confirmButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
            },
        });
    });
})();
