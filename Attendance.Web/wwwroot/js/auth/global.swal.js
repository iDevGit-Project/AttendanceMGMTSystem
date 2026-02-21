(function () {
    document.addEventListener("DOMContentLoaded", function () {
        const el = document.getElementById("globalNotify");
        if (!el) return;
        if (!window.Swal) return;

        const type = (el.dataset.type || "info").toLowerCase();
        const message = el.dataset.message || "";

        // فقط موفقیت ورود (و پیام‌های موفقیت مشابه)
        if (type !== "success") return;

        Swal.fire({
            icon: "success",
            title: "سامانه مدیریت دانش آموزان",
            text: message || "با موفقیت وارد شدید.",
            timer: 1900,
            timerProgressBar: true,
            showConfirmButton: false,
            allowOutsideClick: false,
            allowEscapeKey: false
        });
    });
})();
