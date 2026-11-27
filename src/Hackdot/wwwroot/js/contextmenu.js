// DotOS's own right-click menu. A right-click (or a long press on a touch screen) inside the app opens it instead
// of the browser's menu – except in text fields, which keep the browser's menu so copy and paste work as usual.
// What the menu contains is decided in .NET (ContextMenuService), from the nearest element with data-menu.
(() => {
    const LONG_PRESS_MS = 550;
    const MOVE_TOLERANCE = 10;

    let listener = null;
    let pressTimer = null;
    let pressStart = null;
    let suppressClickUntil = 0;
    let openedByPressAt = 0;

    const isTextField = element =>
        element.closest?.('input, textarea, select, [contenteditable="true"], [data-native-menu]');

    function open(target, x, y) {
        const area = target.closest?.('[data-menu]');
        if (!area || !listener) {
            return false;
        }

        listener.invokeMethodAsync('Open', area.dataset.menu, area.dataset.menuId ?? null, x, y,
            window.innerWidth, window.innerHeight, String(window.getSelection?.() ?? ''));
        return true;
    }

    document.addEventListener('contextmenu', event => {
        if (isTextField(event.target) || !event.target.closest?.('#app')) {
            return;
        }

        event.preventDefault();

        // Android also fires contextmenu after a long press – that menu is already open.
        if (Date.now() - openedByPressAt < 800) {
            return;
        }

        open(event.target, event.clientX, event.clientY);
    });

    // iOS never fires contextmenu, so long presses are timed here.
    document.addEventListener('pointerdown', event => {
        if (event.pointerType !== 'touch' || isTextField(event.target)) {
            return;
        }

        clearTimeout(pressTimer);
        pressStart = { x: event.clientX, y: event.clientY, target: event.target };
        pressTimer = setTimeout(() => {
            if (pressStart && open(pressStart.target, pressStart.x, pressStart.y)) {
                openedByPressAt = Date.now();
                suppressClickUntil = Date.now() + 700;
                navigator.vibrate?.(10);
            }
            pressStart = null;
        }, LONG_PRESS_MS);
    }, { passive: true });

    document.addEventListener('pointermove', event => {
        if (pressStart && Math.hypot(event.clientX - pressStart.x, event.clientY - pressStart.y) > MOVE_TOLERANCE) {
            clearTimeout(pressTimer);
            pressStart = null;
        }
    }, { passive: true });

    for (const type of ['pointerup', 'pointercancel']) {
        document.addEventListener(type, () => {
            clearTimeout(pressTimer);
            pressStart = null;
        }, { passive: true });
    }

    // The finger lifting after a long press must not also "click" what was under it.
    document.addEventListener('click', event => {
        if (Date.now() < suppressClickUntil) {
            event.preventDefault();
            event.stopPropagation();
            suppressClickUntil = 0;
        }
    }, true);

    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            listener?.invokeMethodAsync('Close');
        }
    });

    window.hackdotMenu = {
        subscribe(dotNetRef) {
            listener = dotNetRef;
        },

        copy(text) {
            return navigator.clipboard?.writeText(text).then(() => true, () => false) ?? Promise.resolve(false);
        },

        openUrl(url) {
            window.open(url, '_blank', 'noopener');
        }
    };
})();
