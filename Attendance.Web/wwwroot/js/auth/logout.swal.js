function confirmLogout() {
    if (typeof Swal === "undefined") {
        if (confirm("آیا قصد خروج دارید؟")) {
            document.getElementById("logoutForm").submit();
        }
        return;
    }

    Swal.fire({
        title: "خروج از سیستم",
        text: "آیا ادامه می‌دهید؟",
        icon: "warning",
        showCancelButton: true,
        confirmButtonText: "آری... خروج از سیستم",
        cancelButtonText: "خیر... انصراف",
        reverseButtons: false,
        buttonsStyling: false,
        customClass: {
            actions: "flex gap-2 justify-center mt-5",
            confirmButton: "px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
            cancelButton: "px-3 py-2 bg-slate-100 font-bold text-md text-slate-800 rounded hover:bg-slate-200 transition mt-3"
        }
    }).then(r => {
        if (r.isConfirmed) {
            document.getElementById("logoutForm").submit();
        }
    });
}