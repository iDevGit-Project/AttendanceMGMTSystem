// =========================================================
// Attendance Student
// Professional AJAX Login
// =========================================================

(function () {

    "use strict";

    document.addEventListener(
        "DOMContentLoaded",
        function () {

            // =============================================
            // 1. Elements
            // =============================================

            const form = document.getElementById(
                "loginForm"
            );

            if (!form || typeof Swal === "undefined") {
                return;
            }

            const usernameInput =
                form.querySelector('[name="Username"]');

            const passwordInput =
                form.querySelector('[name="Password"]');

            const submitButton =
                form.querySelector('button[type="submit"]');

            const authCard =
                form.closest(".auth-card");

            if (!usernameInput ||
                !passwordInput ||
                !submitButton) {
                return;
            }

            // AJAX handles validation feedback.
            // Standard server validation remains available
            // when JavaScript is disabled.

            form.noValidate = true;

            authCard?.classList.add(
                "auth-ajax-mode"
            );

            let isSubmitting = false;

            // =============================================
            // 2. Persian / Arabic Character Detection
            // =============================================

            function containsPersianCharacters(value) {

                return /[\u0600-\u06FF]/.test(
                    value || ""
                );
            }

            // =========================================================
            // Login Error - Custom SVG Icon
            // =========================================================

async function showError(message) {

    const errorMessage =
        message || "اطلاعات ورود صحیح نیست. لطفاً دوباره تلاش کنید.";

    return Swal.fire({

        title: "ورود به سامانه ناموفق بود",

        html: `
            <div class="auth-login-custom-icon auth-login-custom-icon-error"
                 aria-hidden="true">

                <svg xmlns="http://www.w3.org/2000/svg"
                     viewBox="0 0 24 24"
                     fill="none"
                     stroke="currentColor"
                     stroke-width="2"
                     stroke-linecap="round"
                     stroke-linejoin="round">

                    <circle cx="12" cy="12" r="9"></circle>
                    <path d="M9 9l6 6"></path>
                    <path d="M15 9l-6 6"></path>

                </svg>

            </div>

            <div class="auth-login-custom-message"></div>
        `,

        confirmButtonText: "تأیید و تلاش مجدد",

        showConfirmButton: true,
        showCancelButton: false,

        buttonsStyling: false,

        allowOutsideClick: false,
        allowEscapeKey: true,

        heightAuto: false,

        customClass: {
            popup: "auth-login-swal auth-login-error-popup",
            title: "auth-login-error-title",
            confirmButton: "auth-login-error-button"
        },

        didOpen: () => {
            const element = Swal.getHtmlContainer()
                ?.querySelector(".auth-login-custom-message");

            if (element) {
                element.textContent = errorMessage;
            }
        }

    });
}

            // =============================================
            // 4. Loading
            // =============================================

            function showLoading() {

                Swal.fire({

                    title:
                        "در حال بررسی اطلاعات ورود",

                    html: `
                        <div dir="rtl"
                             class="auth-login-loading-text">

                            در حال اعتبارسنجی اطلاعات
                            حساب کاربری شما هستیم.

                            <div class="auth-login-loading-caption">
                                لطفاً منتظر بمانید...
                            </div>

                        </div>
                    `,

                    allowOutsideClick: false,

                    allowEscapeKey: false,

                    showConfirmButton: false,

                    customClass: {

                        popup: "auth-login-swal"
                    },

                    didOpen: function () {

                        Swal.showLoading();

                    }
                });
            }

            // =============================================
            // 5. Welcome Toast
            // =============================================

            async function showWelcomeToast(message) {

                const Toast = Swal.mixin({

                    toast: true,

                    position: "top",

                    showConfirmButton: false,

                    timer: 1500,

                    timerProgressBar: true,

                    allowOutsideClick: false,

                    customClass: {

                        popup: "auth-login-toast"
                    }
                });

                await Toast.fire({

                    icon: "success",

                    title:
                        message ||
                        "خوش آمدید؛ ورود شما موفق بود."
                });
            }

            // =============================================
            // 6. Update Remaining Attempts
            // =============================================

            function updateRemainingAttempts(value) {

                if (value === null ||
                    value === undefined) {
                    return;
                }

                const remaining = Number(value);

                if (!Number.isInteger(remaining)) {
                    return;
                }

                let messageElement =
                    document.getElementById(
                        "loginRemainingAttemptsAjax"
                    );

                if (!messageElement) {

                    messageElement =
                        document.createElement("div");

                    messageElement.id =
                        "loginRemainingAttemptsAjax";

                    messageElement.className =
                        "auth-login-attempts";

                    form.parentNode.insertBefore(
                        messageElement,
                        form
                    );
                }

                messageElement.textContent =
                    remaining > 0
                        ? `${remaining} تلاش دیگر برای ورود باقی مانده است.`
                        : "تعداد تلاش‌های مجاز به پایان رسیده است.";
            }

            // =============================================
            // 7. Safe Redirect
            // =============================================

            function redirectToDashboard(redirectUrl) {

                let destination = "/Home/Index";

                try {

                    if (redirectUrl) {

                        const candidate = new URL(
                            redirectUrl,
                            window.location.origin
                        );

                        if (
                            candidate.origin ===
                            window.location.origin
                        ) {

                            destination =
                                candidate.pathname +
                                candidate.search +
                                candidate.hash;
                        }
                    }

                } catch (error) {

                    console.warn(
                        "Invalid login redirect:",
                        error
                    );
                }

                window.location.assign(destination);
            }

            // =============================================
            // 8. Submit Handler
            // =============================================

            form.addEventListener(
                "submit",
                async function (event) {

                    event.preventDefault();

                    // Prevent duplicate submission
                    if (isSubmitting) {
                        return;
                    }

                    isSubmitting = true;

                    submitButton.disabled = true;

                    try {

                        // ---------------------------------
                        // Read Inputs
                        // ---------------------------------

                        const username =
                            usernameInput.value.trim();

                        const password =
                            passwordInput.value.trim();

                        // ---------------------------------
                        // Empty Username
                        // ---------------------------------

                        if (!username) {

                            await showError(
                                "لطفاً نام کاربری خود را وارد کنید."
                            );

                            usernameInput.focus();

                            return;
                        }

                        // ---------------------------------
                        // Empty Password
                        // ---------------------------------

                        if (!password) {

                            await showError(
                                "لطفاً رمز عبور خود را وارد کنید."
                            );

                            passwordInput.focus();

                            return;
                        }

                        // ---------------------------------
                        // Keyboard Language Check
                        // ---------------------------------

                        if (
                            containsPersianCharacters(username)
                        ) {

                            await Swal.fire({

                                icon: "warning",

                                title:
                                    "زبان صفحه‌کلید را بررسی کنید",

                                text:
                                    "لطفاً نام کاربری را با صفحه‌کلید انگلیسی وارد نمایید.",

                                confirmButtonText: "متوجه شدم"
                            });

                            usernameInput.focus();

                            return;
                        }

                        // ---------------------------------
                        // Show Loading
                        // ---------------------------------

                        showLoading();

                        // ---------------------------------
                        // Prepare Form
                        // ---------------------------------

                        const formData =
                            new FormData(form);

                        const response = await fetch(
                            form.action,
                            {

                                method: "POST",

                                credentials:
                                    "same-origin",

                                headers: {

                                    "X-Requested-With":
                                        "XMLHttpRequest",

                                    "Accept":
                                        "application/json"
                                },

                                body: formData
                            }
                        );

                        // ---------------------------------
                        // Read Response
                        // ---------------------------------

                        const responseText =
                            await response.text();

                        let result = null;

                        try {

                            result =
                                JSON.parse(responseText);

                        } catch {

                            throw new Error(
                                "پاسخ سرور معتبر نیست."
                            );
                        }

                        // ---------------------------------
                        // Failed Authentication
                        // ---------------------------------

                        if (
                            !response.ok ||
                            result?.success !== true
                        ) {

                            Swal.close();

                            updateRemainingAttempts(
                                result?.remainingAttempts
                            );

                            await showError(
                                result?.message ||
                                "نام کاربری یا رمز عبور صحیح نیست."
                            );

                            return;
                        }

                        // =================================
                        // 9. SUCCESS
                        // =================================

                        Swal.close();

                        await showWelcomeToast(
                            result.message
                        );

                        redirectToDashboard(
                            result.redirectUrl
                        );

                    } catch (error) {

                        console.error(
                            "AJAX Login Error:",
                            error
                        );

                        Swal.close();

                        await showError(
                            "ارتباط با سرور برقرار نشد یا پاسخ معتبری دریافت نشد. لطفاً دوباره تلاش کنید."
                        );

                    } finally {

                        isSubmitting = false;

                        submitButton.disabled = false;
                    }

                },
                true
            );

        }
    );

})();