// Resize a window on a larger screen by dragging its edges or corners; double-click the title bar to maximize
// (and again to go back). Windows stay centred, so they grow on both sides. Each app's size lives in the CSS
// variables --win-w-<App> and --win-h-<App> on <html> (AppWindow.razor reads them) and is remembered on this device.
(() => {
    const key = 'hackdot.windows.v1';
    const root = document.documentElement;
    const MIN_W = 360;
    const MIN_H = 320;
    const MARGIN = 24; // px kept free around a window (1.5rem in AppWindow.razor.css)
    const wide = matchMedia('(min-width: 768px)');

    let sizes = {};
    try {
        sizes = JSON.parse(localStorage.getItem(key)) || {};
    } catch { /* storage blocked or broken: default sizes */ }

    const apply = app => {
        const size = sizes[app];
        for (const [axis, value] of [['w', size?.w], ['h', size?.h]]) {
            if (value > 0) {
                root.style.setProperty(`--win-${axis}-${app}`, `${Math.round(value)}px`);
            } else {
                root.style.removeProperty(`--win-${axis}-${app}`);
            }
        }
    };

    const save = () => {
        try {
            localStorage.setItem(key, JSON.stringify(sizes));
        } catch { }
    };

    Object.keys(sizes).forEach(apply);

    // A window that can be resized: on a larger screen, and not one half of a split.
    const resizable = element => {
        const win = element?.closest?.('.window');
        return win && wide.matches && !win.classList.contains('pane') ? win : null;
    };

    document.addEventListener('pointerdown', event => {
        const handle = event.target.closest?.('.window-resize[data-edge]');
        const win = resizable(handle);
        if (!win || event.button !== 0) {
            return;
        }

        event.preventDefault();
        handle.setPointerCapture(event.pointerId);

        const app = win.dataset.menuId;
        const edge = handle.dataset.edge;
        const start = { x: event.clientX, y: event.clientY };
        const box = win.getBoundingClientRect();
        const area = win.parentElement.getBoundingClientRect();
        const maxW = area.width - 2 * MARGIN;
        const maxH = area.height - 2 * MARGIN;
        const clamp = (value, min, max) => Math.min(Math.max(min, max), Math.max(min, value));
        win.classList.add('resizing');

        const move = e => {
            // Centred: the edge follows the pointer, so the window grows twice the distance moved.
            const dx = (e.clientX - start.x) * 2;
            const dy = (e.clientY - start.y) * 2;
            const size = { w: box.width, h: box.height };

            if (edge.includes('e')) size.w = box.width + dx;
            if (edge.includes('w')) size.w = box.width - dx;
            if (edge.includes('s')) size.h = box.height + dy;
            if (edge.includes('n')) size.h = box.height - dy;

            sizes[app] = { w: clamp(size.w, MIN_W, maxW), h: clamp(size.h, MIN_H, maxH) };
            apply(app);
        };

        const stop = () => {
            handle.removeEventListener('pointermove', move);
            handle.removeEventListener('pointerup', stop);
            handle.removeEventListener('pointercancel', stop);
            win.classList.remove('resizing');
            save();
        };

        handle.addEventListener('pointermove', move);
        handle.addEventListener('pointerup', stop);
        handle.addEventListener('pointercancel', stop);
    });

    // Double-click the title bar (not its buttons): as big as the desktop, or back to the size before.
    document.addEventListener('dblclick', event => {
        const bar = event.target.closest?.('.titlebar');
        const win = resizable(bar);
        if (!win || event.target.closest('button')) {
            return;
        }

        const app = win.dataset.menuId;
        const current = sizes[app] || {};
        sizes[app] = current.max
            ? { ...(current.before || {}) }
            : { w: 99999, h: 99999, max: true, before: { w: current.w, h: current.h } };
        apply(app);
        save();
    });
})();
