// =========================================================
// Attendance Student - Session Timeout Management
// =========================================================

(function () {

    "use strict";

    document.addEventListener("DOMContentLoaded", async function () {

        const config = document.getElementById(
            "attendance-session-timeout-config"
        );

        const logoutForm = document.getElementById("logoutForm");

        if (!config || !logoutForm || typeof Swal === "undefined") {
            return;
        }

        const statusUrl = config.dataset.statusUrl;
        const renewUrl = config.dataset.renewUrl;

        const warningSeconds = Math.max(
            1,
            Number(config.dataset.warningSeconds) || 60
        );

        const activityThrottleMs = 30000;

        let expiresAt = 0;

        let lastActivityRequestAt = 0;

        let warningVisible = false;

        let requestInProgress = false;

        let logoutStarted = false;

        let warningTimer = null;

        const storageKey =
            "attendance-session-activity-" +
            (config.dataset.userId || "current");


        // =====================================================
        // Anti-Forgery
        // =====================================================

        function getToken() {

            return logoutForm.querySelector(
                'input[name="__RequestVerificationToken"]'
            )?.value || null;
        }


        // =====================================================
        // Remaining Time
        // =====================================================

        function remainingSeconds() {

            return Math.max(
                0,
                Math.ceil((expiresAt - Date.now()) / 1000)
            );
        }


        // =====================================================
        // Set Server Deadline
        // =====================================================

        function setDeadline(seconds) {

            expiresAt = Date.now() + seconds * 1000;
        }


        // =====================================================
        // JSON Request
        // =====================================================

        async function requestJson(url, method = "GET") {

            const options = {

                method,

                credentials: "same-origin",

                headers: {
                    "X-Requested-With": "XMLHttpRequest",
                    "Accept": "application/json"
                }
            };

            if (method === "POST") {

                const token = getToken();

                if (!token) {
                    throw new Error("Anti-Forgery token not found.");
                }

                const formData = new FormData();

                formData.append(
                    "__RequestVerificationToken",
                    token
                );

                options.body = formData;
            }

            const response = await fetch(url, options);

            const text = await response.text();

            let result = null;

            try {
                result = JSON.parse(text);
            } catch {
                throw new Error(
                    "Invalid JSON response. HTTP " + response.status
                );
            }

            return {
                ok: response.ok,
                status: response.status,
                result
            };
        }


        // =====================================================
        // Logout
        // =====================================================

        function logout() {

            if (logoutStarted) return;

            logoutStarted = true;

            clearInterval(warningTimer);

            // ارسال مستقیم فرم POST موجود
            // بدون اجرای confirmLogout()
            logoutForm.submit();
        }


        // =====================================================
        // Read Server Session Status
        // =====================================================

        async function checkSessionStatus() {

            if (logoutStarted) return;

            try {

                const response = await requestJson(statusUrl);

                if (!response.ok ||
                    response.result?.expired === true) {

                    logout();
                    return;
                }

                setDeadline(
                    response.result.remainingSeconds
                );

                updateWarning();

            } catch (error) {

                console.error(
                    "SessionTimeoutStatus:",
                    error
                );

                // در خطای شبکه، نشست را خودکار تمدید نمی‌کنیم.
            }
        }


        // =====================================================
        // Renew Session
        // =====================================================

        async function renewSession(force = false) {

            if (logoutStarted || requestInProgress) {
                return false;
            }

            if (!force && warningVisible) {
                return false;
            }

            const now = Date.now();

            if (!force &&
                now - lastActivityRequestAt < activityThrottleMs) {

                return false;
            }

            requestInProgress = true;

            lastActivityRequestAt = now;

            try {

                const response = await requestJson(
                    renewUrl,
                    "POST"
                );

                if (!response.ok ||
                    response.result?.success !== true) {

                    if (response.status === 401 ||
                        response.result?.expired === true) {

                        logout();
                    }

                    return false;
                }

                setDeadline(
                    response.result.remainingSeconds
                );

                // هماهنگی تب‌های مرورگر
                try {

                    localStorage.setItem(
                        storageKey,
                        JSON.stringify({
                            expiresAt,
                            updatedAt: Date.now()
                        })
                    );

                } catch {
                    // LocalStorage may be disabled.
                }

                if (warningVisible) {
                    Swal.close();
                    warningVisible = false;
                }

                return true;

            } catch (error) {

                console.error("RenewSession:", error);

                return false;

            } finally {

                requestInProgress = false;
            }
        }


        // =====================================================
        // Update Countdown Display
        // =====================================================

        // =====================================================
        // Update Countdown + Circular Progress
        // =====================================================

        function updateCountdownDisplay() {

            const counter = document.getElementById(
                "attendanceTimeoutSeconds"
            );

            if (!counter) return;

            // -----------------------------------------
            // Remaining Seconds
            // -----------------------------------------

            const totalSeconds = remainingSeconds();

            const minutes = Math.floor(totalSeconds / 60);

            const seconds = totalSeconds % 60;

            // -----------------------------------------
            // Format Time (MM:SS)
            // -----------------------------------------

            const timeText =
                String(minutes).padStart(2, "0") +
                ":" +
                String(seconds).padStart(2, "0");

            counter.textContent = timeText.replace(
                /\d/g,
                digit => "۰۱۲۳۴۵۶۷۸۹"[Number(digit)]
            );

            // -----------------------------------------
            // Circular Progress
            // -----------------------------------------

            const circle = counter.closest(
                ".attendance-timeout-counter"
            );

            if (!circle) return;

            const progress = Math.min(
                100,
                Math.max(
                    0,
                    (totalSeconds / warningSeconds) * 100
                )
            );

            circle.style.setProperty(
                "--timeout-progress",
                progress + "%"
            );
        }


        // =====================================================
        // Warning Modal
        // =====================================================

        async function showWarning() {

            if (warningVisible || logoutStarted) return;

            warningVisible = true;

            const result = await Swal.fire({

                title: "آیا می‌خواهید در سیستم بمانید؟",

                html: `
                    <div dir="rtl">

                        <div class="attendance-timeout-description">
                            به دلیل عدم فعالیت، نشست کاربری شما
                            در آستانه پایان است.
                        </div>

                        <div class="attendance-timeout-counter">

                            <span
                                id="attendanceTimeoutSeconds"
                                class="attendance-timeout-seconds">
                                ۰۰:۶۰
                            </span>

                        </div>

                        <div class="attendance-timeout-caption">
                            زمان باقی‌مانده برای تصمیم‌گیری
                        </div>

                    </div>
                `,

                icon: "warning",

                showCancelButton: true,

                // Confirm = Stay
                confirmButtonText: "ماندن در سیستم",

                // Cancel = Leave
                cancelButtonText: "بله، خارج می‌شوم",

                allowOutsideClick: false,

                allowEscapeKey: false,

                buttonsStyling: false,

                customClass: {

                    popup: "attendance-timeout-popup",

                    confirmButton:
                        "attendance-timeout-btn attendance-timeout-stay",

                    cancelButton:
                        "attendance-timeout-btn attendance-timeout-leave"
                },

                didOpen: () => {

                    updateCountdownDisplay();

                    warningTimer = setInterval(() => {

                        const seconds = remainingSeconds();

                        updateCountdownDisplay();

                        if (seconds <= 0) {

                            clearInterval(warningTimer);

                            logout();
                        }

                    }, 250);
                },

                willClose: () => {

                    clearInterval(warningTimer);
                }

            });

            warningVisible = false;

            if (logoutStarted) return;

            if (result.isConfirmed) {

                const renewed = await renewSession(true);

                if (!renewed) {

                    await Swal.fire({
                        icon: "error",
                        title: "تمدید نشست انجام نشد",
                        text: "لطفاً دوباره وارد سیستم شوید."
                    });

                    logout();
                }

                return;
            }

            // Cancel = Leave
            logout();
        }


        // =====================================================
        // Warning Threshold
        // =====================================================

        function updateWarning() {

            if (logoutStarted || !expiresAt) return;

            const seconds = remainingSeconds();

            if (seconds <= 0) {

                logout();
                return;
            }

            if (seconds <= warningSeconds &&
                !warningVisible) {

                showWarning();
            }
        }


        // =====================================================
        // User Activity
        // =====================================================

        function onUserActivity() {

            if (logoutStarted || warningVisible) return;

            renewSession(false);
        }


        // فعالیت واقعی کاربر
        [
            "pointerdown",
            "keydown",
            "touchstart"
        ].forEach(eventName => {

            document.addEventListener(
                eventName,
                onUserActivity,
                { passive: true }
            );
        });


        // =====================================================
        // Multi-Tab Synchronization
        // =====================================================

        window.addEventListener("storage", function (event) {

            if (event.key !== storageKey || !event.newValue) {
                return;
            }

            try {

                const data = JSON.parse(event.newValue);

                if (Number.isFinite(data.expiresAt) &&
                    data.expiresAt > expiresAt) {

                    expiresAt = data.expiresAt;

                    if (warningVisible) {

                        Swal.close();
                        warningVisible = false;
                    }
                }

            } catch {
                // Ignore malformed storage data.
            }
        });


        // =====================================================
        // Restore From Sleep / Hidden Tab
        // =====================================================

        document.addEventListener(
            "visibilitychange",
            function () {

                if (document.visibilityState === "visible") {

                    checkSessionStatus();
                }
            }
        );


        window.addEventListener(
            "focus",
            function () {

                checkSessionStatus();
            }
        );


        // =====================================================
        // Main Clock
        // =====================================================

        setInterval(function () {

            updateWarning();

        }, 1000);


        // =====================================================
        // Initial Status
        // =====================================================

        await checkSessionStatus();

    });

})();