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

// ---- Sync between devices (#214) ----
// AES-256-GCM with the linked devices' key (WebCrypto: in the browser and the Android web view), the link's QR code
// (qrcode-generator, MIT) and a camera scanner (jsQR, Apache-2.0), both loaded only when needed.
(() => {
    const toBytes = (b64) => Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    const toBase64 = (bytes) => {
        let text = "";
        for (let i = 0; i < bytes.length; i += 0x8000) {
            text += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
        }
        return btoa(text);
    };
    const aes = (b64) => crypto.subtle.importKey("raw", toBytes(b64), "AES-GCM", false, ["encrypt", "decrypt"]);
    const scripts = {};
    const load = (name) => scripts[name] ??= new Promise((resolve, reject) => {
        const s = document.createElement("script");
        s.src = `_content/ActivityTracker.UI/js/lib/${name}.js`;
        s.onload = resolve;
        s.onerror = () => { delete scripts[name]; reject(new Error(`${name} could not be loaded`)); };
        document.head.appendChild(s);
    });

    Object.assign(window.tracker, {
        syncEncrypt: async (keyB64, text) => {
            const iv = crypto.getRandomValues(new Uint8Array(12));
            const sealed = new Uint8Array(await crypto.subtle.encrypt({ name: "AES-GCM", iv }, await aes(keyB64), new TextEncoder().encode(text)));
            const all = new Uint8Array(iv.length + sealed.length);
            all.set(iv);
            all.set(sealed, iv.length);
            return toBase64(all);
        },
        syncDecrypt: async (keyB64, data) => {
            try {
                const all = toBytes(data);
                const plain = await crypto.subtle.decrypt({ name: "AES-GCM", iv: all.subarray(0, 12) }, await aes(keyB64), all.subarray(12));
                return new TextDecoder().decode(plain);
            } catch {
                return null; // another key, or damaged
            }
        },
        qrSvg: async (text) => {
            await load("qrcode");
            const qr = qrcode(0, "M");
            qr.addData(text);
            qr.make();
            return qr.createSvgTag({ cellSize: 6, margin: 4, scalable: true });
        },
        copyText: async (text) => {
            try { await navigator.clipboard.writeText(text); return true; } catch { return false; }
        },
        // The Windows app's small window moves from `handle`, not from its buttons (#313, #325): .NET follows the
        // mouse itself (the page's own coordinates shook while the window moved); the page only says when, once per frame.
        dragWindow: (handle, dotnet) => {
            let moving = false, queued = false;
            handle.addEventListener("pointerdown", e => {
                if (e.button !== 0 || e.target.closest("button")) return;
                moving = true;
                handle.setPointerCapture(e.pointerId);
                dotnet.invokeMethodAsync("MoveStart");
            });
            handle.addEventListener("pointermove", () => {
                if (!moving || queued) return;
                queued = true;
                requestAnimationFrame(() => { queued = false; if (moving) dotnet.invokeMethodAsync("Moving"); });
            });
            const end = e => {
                if (!moving) return;
                moving = false;
                if (handle.hasPointerCapture(e.pointerId)) handle.releasePointerCapture(e.pointerId);
                dotnet.invokeMethodAsync("MoveEnd");
            };
            handle.addEventListener("pointerup", end);
            handle.addEventListener("pointercancel", end);
            // Windows keeps a strip over the top of the window: it moves the window from the bar's free part (#351).
            const space = handle.querySelector(".overlay-space");
            if (space) {
                const tell = () => { const r = space.getBoundingClientRect(); dotnet.invokeMethodAsync("DragArea", r.left, r.right); };
                new ResizeObserver(tell).observe(space);
                tell();
            }
        },
        canScan: () => !!(navigator.mediaDevices && navigator.mediaDevices.getUserMedia),
        // Shows the back camera in `video` and reads QR codes until one starts with `prefix`: calls `Scanned(text)`.
        // Returns a handle whose `dispose()` stops the camera; null when the camera can't be opened.
        scanQr: async (video, prefix, dotnet) => {
            await load("jsQR");
            let stream;
            try {
                stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" }, audio: false });
            } catch {
                return null;
            }
            video.srcObject = stream;
            video.setAttribute("playsinline", "");
            await video.play().catch(() => { });
            const canvas = document.createElement("canvas");
            const context = canvas.getContext("2d", { willReadFrequently: true });
            let done = false;
            const stop = () => { done = true; stream.getTracks().forEach((t) => t.stop()); video.srcObject = null; };
            const tick = () => {
                if (done) { return; }
                if (video.readyState >= 2 && video.videoWidth) {
                    canvas.width = video.videoWidth;
                    canvas.height = video.videoHeight;
                    context.drawImage(video, 0, 0);
                    const found = jsQR(context.getImageData(0, 0, canvas.width, canvas.height).data, canvas.width, canvas.height, { inversionAttempts: "dontInvert" });
                    if (found && found.data.toUpperCase().startsWith(prefix.toUpperCase())) {
                        stop();
                        dotnet.invokeMethodAsync("Scanned", found.data);
                        return;
                    }
                }
                setTimeout(tick, 200);
            };
            tick();
            return { dispose: stop };
        },
    });
})();

// ---- Sync now (#220): pull the page down from its top, or come back to the app ----
window.tracker.watchSync = (dotnet) => {
    const pull = document.createElement("div");
    pull.className = "pull-refresh";
    pull.setAttribute("aria-hidden", "true");
    pull.textContent = "↻";
    document.body.appendChild(pull);
    const Threshold = 70;
    let start = null, distance = 0, busy = false;

    const show = (d) => {
        pull.style.transform = `translate(-50%, ${Math.min(d, Threshold + 20) - 48}px) rotate(${d * 3}deg)`;
        pull.style.opacity = Math.min(1, d / Threshold);
        pull.classList.toggle("ready", d >= Threshold);
    };
    const hide = () => { pull.classList.remove("ready", "spinning"); pull.style.opacity = 0; pull.style.transform = "translate(-50%, -48px)"; };
    const syncNow = async () => {
        if (busy) { return; }
        busy = true;
        try { await dotnet.invokeMethodAsync("SyncNow"); } catch { } finally { busy = false; }
    };

    window.addEventListener("touchstart", (e) => {
        start = window.scrollY <= 0 && e.touches.length === 1 && !e.target.closest("input, textarea, select, .tb-grip")
            ? { x: e.touches[0].clientX, y: e.touches[0].clientY } : null;
        distance = 0;
    }, { passive: true });
    window.addEventListener("touchmove", (e) => {
        if (!start || busy) { return; }
        const dy = e.touches[0].clientY - start.y, dx = Math.abs(e.touches[0].clientX - start.x);
        if (dy <= 0 || dx > dy) { if (distance) { hide(); } start = dx > dy ? null : start; distance = 0; return; }
        distance = dy * .55;
        show(distance);
    }, { passive: true });
    window.addEventListener("touchend", async () => {
        const ready = start && distance >= Threshold;
        start = null;
        distance = 0;
        if (!ready || busy) { hide(); return; }
        if (!(await dotnet.invokeMethodAsync("IsLinked"))) { hide(); return; }
        pull.classList.add("spinning");
        await syncNow();
        hide();
    });
    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible") { syncNow(); }
    });
    hide();
};

// ---- Rewards you can see (#235): "+N XP" and a spinning coin float up from what was just tapped ----
(() => {
    let last = null;
    document.addEventListener("pointerdown", (e) => { last = { target: e.target, x: e.clientX, y: e.clientY, at: Date.now() }; }, true);

    window.tracker.popReward = (xp, gold) => {
        // Only right after a tap: a change from the sync or a timer has nothing to float from.
        if (!last || Date.now() - last.at > 4000) { return; }
        const anchor = last.target instanceof Element ? last.target.closest("button, label, input, a, li") : null;
        let x = last.x, y = last.y;
        if (anchor && anchor.isConnected) {
            const r = anchor.getBoundingClientRect();
            if (r.width > 0 && r.width < 120) { x = r.left + r.width / 2; }
            y = r.top;
        }
        const pop = document.createElement("div");
        pop.className = "reward-pop";
        pop.setAttribute("aria-hidden", "true");
        if (xp > 0) {
            const text = document.createElement("span");
            text.className = "reward-xp";
            text.textContent = `+${xp} XP`;
            pop.append(text);
        }
        if (gold > 0) {
            const coin = document.createElement("span");
            coin.className = "reward-gold";
            const sprite = document.createElement("span");
            sprite.className = "coin spin";
            coin.append(sprite, document.createTextNode(`+${gold}`));
            pop.append(coin);
        }
        x = Math.min(Math.max(x, 48), window.innerWidth - 48); // all of it on the screen
        pop.style.left = `${Math.round(x)}px`;
        pop.style.top = `${Math.round(y)}px`;
        document.body.append(pop);
        pop.addEventListener("animationend", (e) => { if (e.target === pop) { pop.remove(); } });
        setTimeout(() => pop.remove(), 3000);
    };
})();

// ---- Props (#262): Titi's cats live on the app. Each sits on top of a box with room above it, or on the tab bar, one
// place each; it faces front ~15 s, then turns ~10-14 s, and moves now and then, or when the page changes. ----
(() => {
    const SIZE = 60; // the 30-pixel drawings at 2x
    const cats = new Map();
    const rand = (min, max) => min + Math.random() * (max - min);
    let path = location.pathname;

    window.tracker.setProps = (list) => {
        const ids = new Set(list.map((p) => p.id));
        for (const [id, cat] of cats) {
            if (!ids.has(id)) { cat.el.remove(); cats.delete(id); }
        }
        for (const p of list) {
            if (cats.has(p.id)) { continue; }
            const el = document.createElement("div");
            el.className = "prop";
            el.setAttribute("aria-hidden", "true");
            el.dataset.prop = p.id;
            const img = document.createElement("img");
            img.alt = "";
            img.src = p.front;
            el.append(img);
            new Image().src = p.side; // ready for its first turn
            cats.set(p.id, { front: p.front, side: p.side, el, img, turned: false, turnAt: Date.now() + rand(4000, 15000), moveAt: 0, away: 0 });
        }
    };

    // Where a cat may sit: the top of a box of the page, or the tab bar when it is at the bottom.
    function perches() {
        const list = [];
        const nav = document.querySelector(".nav");
        const navTop = nav ? nav.getBoundingClientRect().top : window.innerHeight;
        for (const card of document.querySelectorAll(".content .card, .content .todo-card")) {
            if (card.closest(".modal, .day-panel, .shop-offer, .trial-bar, details:not([open])")) { continue; }
            const r = card.getBoundingClientRect();
            if (r.width < SIZE + 24 || r.top - SIZE < 0 || r.top > navTop - 8) { continue; }
            const style = getComputedStyle(card);
            if (style.overflow !== "visible" || style.visibility === "hidden") { continue; }
            list.push({ el: card, rect: r, free: true });
        }
        if (nav) {
            const r = nav.getBoundingClientRect();
            if (r.width > r.height && r.width > SIZE) { list.push({ el: nav, rect: r, free: false }); } // a bar, not the side rail
        }
        return list;
    }

    // Room above a box: at each point, the page around it or the bare part of a box (no text, control or picture), and no other cat.
    function roomAbove(perch, x, others) {
        const left = perch.rect.left + x, top = perch.rect.top - SIZE;
        for (const o of others) {
            const r = o.getBoundingClientRect();
            if (r.left < left + SIZE && r.right > left && r.top < top + SIZE && r.bottom > top) { return false; }
        }
        if (!perch.free) { return true; }
        for (let i = 0; i <= 4; i++) {
            for (let j = 0; j <= 4; j++) {
                const px = left + 6 + i * (SIZE - 12) / 4, py = top + 6 + j * (SIZE - 12) / 4;
                const hit = document.elementsFromPoint(px, py).find((e) => !e.closest(".prop"));
                if (!hit || !(hit.contains(perch.el) || empty(hit))) { return false; }
            }
        }
        return true;
    }

    // The bare part of a box, or of a see-through layout block (a page head): no text, control or picture at that
    // point, and no other drawn block (a group of buttons has a background).
    function empty(el) {
        if (el.matches("button, a, input, select, textarea, label, img, svg, svg *, canvas, video, [role=button], li, p, h1, h2, h3, span")) { return false; }
        if ([...el.childNodes].some((n) => n.nodeType === Node.TEXT_NODE && n.textContent.trim() !== "")) { return false; }
        if (el.matches(".card")) { return true; }
        const style = getComputedStyle(el);
        const clear = style.backgroundImage === "none" && /^(transparent|rgba\(.*,\s*0\))$/.test(style.backgroundColor);
        return clear && parseFloat(style.borderTopWidth) === 0 && parseFloat(style.borderLeftWidth) === 0;
    }

    function place(cat) {
        const others = [...cats.values()].filter((c) => c !== cat && c.el.isConnected).map((c) => c.el);
        const list = perches();
        cat.moveAt = Date.now() + rand(60000, 120000);
        cat.away = 0;
        for (let tries = 0; tries < 40 && list.length > 0; tries++) {
            const perch = list[Math.floor(Math.random() * list.length)];
            const x = Math.round(rand(10, perch.rect.width - SIZE - 10));
            if (!roomAbove(perch, x, others)) { continue; }
            if (getComputedStyle(perch.el).position === "static") { perch.el.style.position = "relative"; }
            cat.el.style.left = `${x}px`;
            cat.el.classList.toggle("flip", Math.random() < .5);
            perch.el.append(cat.el);
            return;
        }
        cat.el.remove(); // no room anywhere: away for now
        cat.moveAt = Date.now() + 5000;
    }

    // A new tab (#271): the cats leave the page that goes, and sit on the new one as soon as it's drawn.
    // The new page is drawn once the DOM settles: placed 40 ms after its last change, or after 600 ms at most.
    let navTimer = 0, navLimit = 0, watching = null;
    function settle() {
        clearTimeout(navTimer); clearTimeout(navLimit);
        watching?.disconnect(); watching = null;
        requestAnimationFrame(() => { for (const cat of cats.values()) { place(cat); } });
    }
    function onNavigate() {
        if (location.pathname === path || cats.size === 0) { path = location.pathname; return; }
        path = location.pathname;
        for (const cat of cats.values()) { cat.el.remove(); }
        watching?.disconnect();
        watching = new MutationObserver(() => { clearTimeout(navTimer); navTimer = setTimeout(settle, 40); });
        watching.observe(document.querySelector(".content") ?? document.body, { childList: true, subtree: true });
        navTimer = setTimeout(settle, 150);
        navLimit = setTimeout(settle, 600);
    }
    const push = history.pushState;
    history.pushState = function (...args) { const result = push.apply(this, args); onNavigate(); return result; };
    addEventListener("popstate", onNavigate);

    setInterval(() => {
        if (cats.size === 0) { return; }
        const now = Date.now();
        const moved = location.pathname !== path;
        path = location.pathname;
        for (const cat of cats.values()) {
            if (now >= cat.turnAt) {
                cat.turned = !cat.turned;
                cat.img.src = cat.turned ? cat.side : cat.front;
                cat.turnAt = now + (cat.turned ? rand(10000, 14000) : rand(14000, 16000));
            }
            if (moved) { cat.moveAt = now + 500; continue; } // placed again once the new page is drawn
            const r = cat.el.isConnected ? cat.el.getBoundingClientRect() : null;
            const seen = r && r.width > 0 && r.bottom > 0 && r.top < window.innerHeight;
            cat.away = seen ? 0 : cat.away + 1;
            if (!cat.el.isConnected || now >= cat.moveAt || cat.away >= 3) { place(cat); }
        }
    }, 1000);
})();
