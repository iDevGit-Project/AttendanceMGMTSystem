(function () {
    "use strict";

    // Attendance-Dashboard-Calendar v2.0
    // فایل محلی هر سال، بدون وابستگی به API خارجی.
    const cache = new Map();
    const manifestCache = new Map();

    async function fetchJson(url) {
        const controller = new AbortController();
        const timer = window.setTimeout(() => controller.abort(), 8000);
        try {
            const response = await fetch(url.href, {
                credentials: "same-origin",
                headers: { Accept: "application/json" },
                signal: controller.signal
            });
            if (!response.ok) throw new Error("Calendar HTTP error.");
            return await response.json();
        } finally {
            window.clearTimeout(timer);
        }
    }

    async function loadManifest(base) {
        const url = new URL("index.json", base);
        if (!manifestCache.has(url.href)) {
            manifestCache.set(url.href, fetchJson(url).then(data => {
                if (!data || data.schemaVersion !== 1 ||
                    !Array.isArray(data.years) ||
                    data.years.some(year => !Number.isInteger(year))) {
                    throw new Error("Invalid calendar manifest.");
                }
                return new Set(data.years);
            }));
        }
        try {
            return await manifestCache.get(url.href);
        } catch (error) {
            manifestCache.delete(url.href);
            throw error;
        }
    }

    function validateYear(data, year) {
        if (!data || data.schemaVersion !== 1 || data.year !== year ||
            !Array.isArray(data.days)) {
            throw new Error("Invalid calendar schema.");
        }

        const days = new Map();
        for (const item of data.days) {
            if (!item || !Number.isInteger(item.month) ||
                !Number.isInteger(item.day) || item.month < 1 ||
                item.month > 12 || item.day < 1 ||
                item.day > (item.month <= 6 ? 31 : 30) ||
                typeof item.isOfficialHoliday !== "boolean" ||
                !Array.isArray(item.titles) || !item.titles.length ||
                item.titles.some(title => typeof title !== "string" ||
                    !title.trim() || title.length > 300)) {
                throw new Error("Invalid calendar event.");
            }
            const key = item.month + "/" + item.day;
            if (days.has(key)) {
                throw new Error("Duplicate calendar day.");
            }
            days.set(key, item);
        }
        return days;
    }

    async function loadYear(baseUrl, year) {
        if (!Number.isInteger(year) || year < 1 || year > 9377 || !baseUrl) {
            return { status: "unavailable", days: new Map() };
        }
        const base = new URL(baseUrl, document.baseURI);
        const url = new URL(String(year) + ".json", base);
        if (url.origin !== window.location.origin) {
            return { status: "error", days: new Map() };
        }

        const key = url.href;
        if (cache.has(key)) return cache.get(key);

        const pending = (async function () {
            try {
                const years = await loadManifest(base);
                if (!years.has(year)) {
                    return { status: "unavailable", days: new Map() };
                }
                return { status: "ready", days: validateYear(await fetchJson(url), year) };
            } catch {
                return { status: "error", days: new Map() };
            }
        })();

        cache.set(key, pending);
        const result = await pending;
        // امکان بازیابی پس از خطای موقت یا اضافه شدن فایل سال جدید.
        if (result.status !== "ready") cache.delete(key);
        return result;
    }

    window.AttendanceCalendarEvents = Object.freeze({ loadYear });
})();
