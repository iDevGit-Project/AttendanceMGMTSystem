(function () {
    document.addEventListener("DOMContentLoaded", function () {
        const el = document.getElementById("loginNotify");
        if (!el) return;
        if (!window.Swal) return;

        const type = (el.dataset.type || "info").toLowerCase();
        const message = el.dataset.message || "";

        // در راه ۱ اینجا success نداریم (موفقیت Redirect می‌شود)
        if (type === "success") return;

        const icon = type === "error" ? "error" : "info";

        Swal.fire({
            icon,
            title: "خطا",
            text: message || "عملیات ورود ناموفق بود.",
            allowOutsideClick: false,
            allowEscapeKey: true,
            buttonsStyling: false,
            confirmButtonText: "قبول و بازگشت",
            customClass: {
                confirmButton:
                    "px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
            },
        });
    });
})();
