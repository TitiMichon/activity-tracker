// Small JS helpers called from Blazor via IJSRuntime.
window.tracker = {
    storageGet: (key) => localStorage.getItem(key),
    storageSet: (key, value) => localStorage.setItem(key, value),
    storageRemove: (key) => localStorage.removeItem(key),
    download: (fileName, text, type) => {
        const url = URL.createObjectURL(new Blob([text], { type: type || "application/json" }));
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    userAgent: () => navigator.userAgent,
    scrollToEnd: (el) => { if (el) { el.scrollLeft = el.scrollWidth; } },

    // ---- Track (#111) and Activities (#119) tabs: reordering the blocks, and swiping between the views ----

    // Drag and drop of the blocks inside `list` by their grip (`.tb-grip`), with a finger or the mouse (pointer events;
    // the grip has `touch-action: none`, so the page does not scroll meanwhile). The blocks that move have a `data-sort-id`;
    // a block moves among those of its own parent (a group of activities, say). Only the grip starts a drag, so a long
    // press on a block still opens its editor. On drop, calls `Move(id, to)` with the new position among them.
    trackSort: (list, dotnet) => {
        let drag = null;

        const reset = (items) => {
            list.classList.remove("sorting");
            for (const b of items) { b.style.transform = ""; b.classList.remove("dragging"); }
        };
        const down = (e) => {
            const grip = e.target.closest(".tb-grip");
            if (!grip || drag || (e.pointerType === "mouse" && e.button !== 0)) { return; }
            const block = grip.closest("[data-sort-id]");
            const items = block ? [...block.parentElement.querySelectorAll(":scope > [data-sort-id]")] : [];
            const from = items.indexOf(block);
            if (from < 0) { return; }
            e.preventDefault();
            grip.setPointerCapture(e.pointerId);
            const rects = items.map(b => b.getBoundingClientRect());
            const gap = parseFloat(getComputedStyle(block.parentElement).rowGap) || 0;
            drag = { id: e.pointerId, grip, block, items, rects, from, to: from, y: e.clientY, shift: rects[from].height + gap };
            window.tracker.sorting = true;
            list.classList.add("sorting");
            block.classList.add("dragging");
        };
        const move = (e) => {
            if (!drag || e.pointerId !== drag.id) { return; }
            e.preventDefault();
            const dy = e.clientY - drag.y;
            const r = drag.rects[drag.from];
            const middle = r.top + r.height / 2 + dy;
            let to = drag.from;
            drag.rects.forEach((o, i) => {
                const mid = o.top + o.height / 2;
                if (i > drag.from && middle > mid) { to = i; }
                if (i < drag.from && middle < mid && to >= drag.from) { to = i; }
            });
            drag.to = to;
            drag.items.forEach((b, i) => {
                if (b === drag.block) { b.style.transform = `translateY(${dy}px)`; return; }
                const offset = drag.from < to && i > drag.from && i <= to ? -drag.shift
                    : to < drag.from && i >= to && i < drag.from ? drag.shift : 0;
                b.style.transform = offset ? `translateY(${offset}px)` : "";
            });
        };
        const up = async (e) => {
            if (!drag || e.pointerId !== drag.id) { return; }
            const { from, to, items, block } = drag;
            drag = null;
            window.tracker.sorting = false;
            if (e.type === "pointerup" && from !== to) {
                list.classList.remove("sorting"); // no transition back: the blocks are moved in place
                try { await dotnet.invokeMethodAsync("Move", block.dataset.sortId, to); } catch { }
            }
            reset(items);
        };
        // No context menu (the editor) from a long press on the grip, nor while dragging.
        const menu = (e) => {
            if (drag || e.target.closest(".tb-grip")) { e.preventDefault(); e.stopPropagation(); }
        };

        list.addEventListener("pointerdown", down);
        list.addEventListener("pointermove", move);
        list.addEventListener("pointerup", up);
        list.addEventListener("pointercancel", up);
        list.addEventListener("contextmenu", menu, true);
        return {
            dispose: () => {
                list.removeEventListener("pointerdown", down);
                list.removeEventListener("pointermove", move);
                list.removeEventListener("pointerup", up);
                list.removeEventListener("pointercancel", up);
                list.removeEventListener("contextmenu", menu, true);
            },
        };
    },

    // A clearly horizontal swipe on the page around `el` (a finger, or a mouse drag) calls `Swipe(+1)` when going left (the view on the
    // right comes in) and `Swipe(-1)` when going right. Vertical moves stay scrolls; a drag of a block, a swipe that
    // starts in a field or in something that scrolls sideways, and a slow or short move are ignored.
    trackSwipe: (page, dotnet) => {
        const el = page.closest("main") || page; // below a short view too
        let start = null;
        const scrollsSideways = (node) => {
            for (; node && node !== el; node = node.parentElement) {
                const x = getComputedStyle(node).overflowX;
                if ((x === "auto" || x === "scroll") && node.scrollWidth > node.clientWidth + 1) { return true; }
            }
            return false;
        };
        const begin = (x, y, target) => {
            start = window.tracker.sorting || target.closest(".tb-grip, input, textarea, select") || scrollsSideways(target)
                ? null : { x, y, t: Date.now() };
        };
        const end = (x, y) => {
            if (!start || window.tracker.sorting) { start = null; return; }
            const dx = x - start.x, dy = y - start.y, quick = Date.now() - start.t < 800;
            start = null;
            if (quick && Math.abs(dx) >= 60 && Math.abs(dx) > 2 * Math.abs(dy)) {
                dotnet.invokeMethodAsync("Swipe", dx < 0 ? 1 : -1).catch(() => { });
            }
        };
        const touchStart = (e) => e.touches.length === 1 ? begin(e.touches[0].clientX, e.touches[0].clientY, e.target) : (start = null);
        const touchEnd = (e) => e.changedTouches.length === 1 && end(e.changedTouches[0].clientX, e.changedTouches[0].clientY);
        const cancel = () => { start = null; };
        // Touches come as touch events; the pointer events are for the mouse (and a pen).
        const pointerDown = (e) => e.pointerType !== "touch" && e.button === 0 && begin(e.clientX, e.clientY, e.target);
        const pointerUp = (e) => e.pointerType !== "touch" && end(e.clientX, e.clientY);

        el.addEventListener("touchstart", touchStart, { passive: true });
        el.addEventListener("touchend", touchEnd, { passive: true });
        el.addEventListener("touchcancel", cancel, { passive: true });
        el.addEventListener("pointerdown", pointerDown);
        el.addEventListener("pointerup", pointerUp);
        return {
            dispose: () => {
                el.removeEventListener("touchstart", touchStart);
                el.removeEventListener("touchend", touchEnd);
                el.removeEventListener("touchcancel", cancel);
                el.removeEventListener("pointerdown", pointerDown);
                el.removeEventListener("pointerup", pointerUp);
            },
        };
    },

    // A side swipe on an item of Today or Backlog (#129): the row follows the finger, and released far enough it
    // calls SwipeItem(id) (the page moves it to the other list); otherwise it slides back.
    trackItemSwipe: (list, dotnet) => {
        let drag = null;
        const begin = (x, y, target) => {
            const row = target.closest("li[data-swipe-id]");
            drag = row && list.contains(row) && !target.closest("input, select, textarea, .todo-edit")
                ? { row, x, y, dx: 0, sideways: false } : null;
        };
        const move = (x, y, e) => {
            if (!drag) { return; }
            const dx = x - drag.x, dy = y - drag.y;
            if (!drag.sideways) {
                if (Math.abs(dy) > 12 && Math.abs(dy) > Math.abs(dx)) { drag = null; return; }
                if (Math.abs(dx) < 12) { return; }
                drag.sideways = true;
                drag.row.classList.add("swiping");
            }
            if (e.cancelable) { e.preventDefault(); }
            drag.dx = dx;
            drag.row.style.transform = `translateX(${dx}px)`;
        };
        const end = () => {
            if (!drag) { return; }
            const { row, dx, sideways } = drag;
            drag = null;
            if (!sideways) { return; }
            row.classList.remove("swiping");
            row.style.transform = "";
            if (Math.abs(dx) >= Math.min(100, row.offsetWidth / 3)) {
                dotnet.invokeMethodAsync("SwipeItem", row.dataset.swipeId).catch(() => { });
            }
        };
        const touchStart = (e) => e.touches.length === 1 ? begin(e.touches[0].clientX, e.touches[0].clientY, e.target) : (drag = null);
        const touchMove = (e) => e.touches.length === 1 && move(e.touches[0].clientX, e.touches[0].clientY, e);
        const pointerDown = (e) => e.pointerType !== "touch" && e.button === 0 && begin(e.clientX, e.clientY, e.target);
        const pointerMove = (e) => e.pointerType !== "touch" && move(e.clientX, e.clientY, e);
        const pointerUp = (e) => e.pointerType !== "touch" && end();

        list.addEventListener("touchstart", touchStart, { passive: true });
        list.addEventListener("touchmove", touchMove, { passive: false });
        list.addEventListener("touchend", end, { passive: true });
        list.addEventListener("touchcancel", end, { passive: true });
        list.addEventListener("pointerdown", pointerDown);
        window.addEventListener("pointermove", pointerMove);
        window.addEventListener("pointerup", pointerUp);
        return {
            dispose: () => {
                list.removeEventListener("touchstart", touchStart);
                list.removeEventListener("touchmove", touchMove);
                list.removeEventListener("touchend", end);
                list.removeEventListener("touchcancel", end);
                list.removeEventListener("pointerdown", pointerDown);
                window.removeEventListener("pointermove", pointerMove);
                window.removeEventListener("pointerup", pointerUp);
            },
        };
    },

    // ---- Color presets (#148) ----
    // The preset's CSS variables on <html>, or none for "My colors". Kept in localStorage so the next start shows them
    // at once, before the data is loaded.
    applyLook: (vars) => {
        const root = document.documentElement;
        const previous = JSON.parse(localStorage.getItem("tracker-look") || "{}");
        Object.keys(previous).forEach(name => root.style.removeProperty(name));
        Object.entries(vars || {}).forEach(([name, value]) => root.style.setProperty(name, value));
        if (vars) { localStorage.setItem("tracker-look", JSON.stringify(vars)); } else { localStorage.removeItem("tracker-look"); }
        const meta = document.querySelector('meta[name="theme-color"]');
        if (meta) { meta.content = (vars && vars["--bg"]) || "#4f46e5"; }
    },

    // ---- Reminders (local notifications, shown while the app is open) ----
    notificationPermission: () => ("Notification" in window) ? Notification.permission : "unsupported",
    requestNotifications: async () => {
        if (!("Notification" in window)) { return "unsupported"; }
        if (Notification.permission !== "default") { return Notification.permission; }
        return await Notification.requestPermission();
    },
    notify: async (title, body) => {
        if (!("Notification" in window) || Notification.permission !== "granted") { return; }
        const options = { body, icon: "icon-192.png", badge: "icon-192.png", tag: body };
        // Mobile browsers only allow notifications through the service worker.
        const registration = navigator.serviceWorker && await navigator.serviceWorker.getRegistration();
        if (registration) {
            await registration.showNotification(title, options);
        } else {
            new Notification(title, options);
        }
    },
};

// The last color preset, at once (see applyLook).
try {
    const look = JSON.parse(localStorage.getItem("tracker-look") || "null");
    if (look) { Object.entries(look).forEach(([name, value]) => document.documentElement.style.setProperty(name, value)); }
} catch { }

// Ask the browser not to evict our local data under storage pressure.
if (navigator.storage && navigator.storage.persist) {
    navigator.storage.persist().catch(() => { });
}
