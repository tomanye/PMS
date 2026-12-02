/* BSC offline capture + PWA registration.
   - Registers the service worker.
   - Queues mutating requests (KPI actuals, check-ins) in localStorage when offline.
   - Flushes the queue automatically on reconnect and after sign-in.
   Requires: a global CSRF token available at #bscGlobalAntiForgery (layout). */
(function () {
    const QUEUE_KEY = "bsc:offlineQueue:v1";
    const QUEUEABLE = [
        "/SubmitActualJson",
        "/RecordQuarterActualJson",
        "/SubmitCheckInJson",
        "/CommentJson"
    ];

    function loadQueue() {
        try { return JSON.parse(localStorage.getItem(QUEUE_KEY) || "[]"); }
        catch { return []; }
    }
    function saveQueue(queue) {
        localStorage.setItem(QUEUE_KEY, JSON.stringify(queue.slice(-200)));
        renderIndicator(queue.length);
    }
    function readToken() {
        var el = document.getElementById("bscGlobalAntiForgery");
        return el ? (el.querySelector("input[name='__RequestVerificationToken']")?.value || el.textContent.trim()) : null;
    }

    function renderIndicator(count) {
        let bar = document.getElementById("bscOfflineBar");
        if (!bar) {
            bar = document.createElement("div");
            bar.id = "bscOfflineBar";
            bar.style.cssText = "position:fixed;bottom:12px;right:12px;z-index:9999;padding:8px 14px;border-radius:10px;font-size:12px;font-weight:600;box-shadow:0 6px 18px rgba(2,6,23,.25);";
            document.body.appendChild(bar);
        }
        if (!navigator.onLine) {
            bar.style.background = "#fef3c7"; bar.style.color = "#92400e"; bar.style.border = "1px solid #fcd34d";
            bar.textContent = count > 0 ? `Offline — ${count} item(s) queued on this device` : "Offline — changes will be queued";
            bar.style.display = "block";
        } else if (count > 0) {
            bar.style.background = "#dbeafe"; bar.style.color = "#1e40af"; bar.style.border = "1px solid #93c5fd";
            bar.textContent = `Syncing ${count} queued item(s)…`;
            bar.style.display = "block";
        } else {
            bar.style.display = "none";
        }
    }

    function isQueueable(url) {
        if (typeof url !== "string") return false;
        return QUEUEABLE.some((fragment) => url.includes(fragment));
    }

    // Wrap fetch: queue mutating calls while offline instead of failing.
    const originalFetch = window.fetch;
    window.fetch = async function (input, init) {
        const url = typeof input === "string" ? input : (input && input.url) || "";
        const method = ((init && init.method) || (input && input.method) || "GET").toUpperCase();
        if (navigator.onLine || method !== "POST" || !isQueueable(url)) {
            return originalFetch.apply(this, arguments);
        }
        const queue = loadQueue();
        queue.push({
            url: url,
            body: (init && init.body) || null,
            queuedAtUtc: new Date().toISOString()
        });
        saveQueue(queue);
        // Resolve like a 202 Accepted so calling UI code shows a queued (not failed) state.
        return new Response(JSON.stringify({ ok: true, queued: true, message: "Saved offline — will sync automatically when back online." }),
            { status: 202, headers: { "Content-Type": "application/json" } });
    };

    async function flushQueue() {
        const queue = loadQueue();
        if (queue.length === 0 || !navigator.onLine) return;
        const token = readToken();
        const remaining = [];
        let synced = 0;
        for (const item of queue) {
            try {
                const response = await originalFetch(item.url, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "X-Offline-Replay": "true",
                        ...(token ? { "RequestVerificationToken": token } : {})
                    },
                    body: item.body
                });
                if (response.ok) synced++;
                else remaining.push(item); // keep for the next cycle (server will dedupe/reject safely)
            } catch {
                remaining.push(item);
            }
        }
        saveQueue(remaining);
        if (synced > 0 && window.bscCrud?.notifySuccess) {
            window.bscCrud.notifySuccess(`${synced} offline item(s) synced.`);
            if (window.bscCrud?.request) {
                window.bscCrud.request("/api/v1/offline-sync/report", { method: "POST", body: { synced: synced }, showLoading: false }).catch(() => { });
            }
        }
    }

    window.addEventListener("online", () => { renderIndicator(loadQueue().length); flushQueue(); });
    window.addEventListener("offline", () => renderIndicator(loadQueue().length));
    document.addEventListener("visibilitychange", () => { if (!document.hidden) flushQueue(); });

    // PWA
    if ("serviceWorker" in navigator && location.protocol.startsWith("http")) {
        window.addEventListener("load", () => {
            navigator.serviceWorker.register("/sw.js").catch(() => { /* SW optional */ });
        });
    }

    document.addEventListener("DOMContentLoaded", () => {
        renderIndicator(loadQueue().length);
        if (navigator.onLine && loadQueue().length > 0) flushQueue();
    });

    window.bscOffline = { flush: flushQueue, queueSize: () => loadQueue().length };
})();
