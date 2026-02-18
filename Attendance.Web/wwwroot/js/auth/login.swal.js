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
                title: "ورود موفق",
                text: message,
                timer: 1400,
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
            buttonsStyling: false,
            customClass: {
                confirmButton: "inline-block w-full px-3 py-2 bg-rose-600 text-sm text-white rounded hover:bg-rose-700 transition mt-3"
            }
        });
    });
})();
