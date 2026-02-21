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
                    "inline-block w-full justify-between gap-4 px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
            },
        });
    });
})();

//(function () {
//    function hasSwal() {
//        return typeof window.Swal !== "undefined" && typeof window.Swal.fire === "function";
//    }

//    document.addEventListener("DOMContentLoaded", function () {
//        const el = document.getElementById("loginNotify");
//        if (!el) return;

//        const type = (el.dataset.type || "info").toLowerCase();
//        const message = el.dataset.message || "";
//        const redirect = el.dataset.redirect || ""; // ممکنه اصلاً نباشه

//        // اگر Swal نبود، حداقل alert کنیم که بی‌صدا از کار نیفته
//        if (!hasSwal()) {
//            if (message) alert(message);
//            if (type === "success") {
//                window.location.href = redirect || "/";
//            }
//            return;
//        }

//        const icon = type === "success" ? "success" : (type === "error" ? "error" : "info");

//        // SUCCESS => تایم‌دار + انتقال
//        if (type === "success") {
//            Swal.fire({
//                icon,
//                title: "خوش آمدید...",
//                text: message || "ورود با موفقیت انجام شد.",
//                timer: 1600,
//                timerProgressBar: true,
//                showConfirmButton: false,
//                allowOutsideClick: false,
//                allowEscapeKey: false
//            }).then(() => {
//                window.location.href = redirect || "/";
//            });
//            return;
//        }

//        // ERROR/INFO => فقط نمایش پیام
//        Swal.fire({
//            icon,
//            title: type === "error" ? "خطا" : "اطلاع",
//            text: message || "عملیات ورود ناموفق بود.",
//            allowOutsideClick: false,
//            allowEscapeKey: true,
//            buttonsStyling: false,
//            confirmButtonText: "قبول و بازگشت",
//            customClass: {
//                confirmButton:
//                    type === "error"
//                        ? "inline-block w-full justify-between gap-4 px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3"
//                        : "inline-block w-full justify-between gap-4 px-3 py-2 bg-slate-100 font-bold text-slate-800 text-md rounded hover:bg-slate-200 transition mt-3"
//            }
//        });
//    });
//})();
