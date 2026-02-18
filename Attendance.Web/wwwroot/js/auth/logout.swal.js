function confirmLogout() {
    if (typeof Swal === "undefined") {
        if (confirm("آیا قصد خروج دارید؟")) {
            document.getElementById("logoutForm").submit();
        }
        return;
    }

    Swal.fire({
        title: "خروج از سیستم",
        text: "آیا قصد خروج دارید؟",
        icon: "warning",
        allowOutsideClick: false,
        animation: true,
        allowEscapeKey: true,
        showCancelButton: true,
        buttonsStyling: false,
        confirmButtonText: 'خروج از سیستم',
        cancelButtonText: 'انصراف',
        customClass: {
            cancelButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-slate-100 font-bold text-md text-slate-800 rounded hover:bg-slate-200 transition mt-3",
            confirmButton: "inline-block w-full justify-between gap-4 px-3 py-2 bg-rose-100/70 font-bold text-rose-800 text-md rounded hover:bg-rose-200 transition mt-3",
        },
    }).then(r => {
        if (r.isConfirmed) {
            document.getElementById("logoutForm").submit();
        }
    });
}