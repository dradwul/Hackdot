// Drag the divider between two windows side by side. The ratio lives in the CSS variable --split (0.3–0.7)
// and is remembered on this device; double-click the divider to go back to half and half.
(() => {
    const key = 'hackdot.split.v1';
    const root = document.documentElement;
    const clamp = value => Math.min(0.7, Math.max(0.3, value));

    try {
        const saved = parseFloat(localStorage.getItem(key));
        if (saved >= 0.3 && saved <= 0.7) {
            root.style.setProperty('--split', String(saved));
        }
    } catch { /* storage blocked: start at half and half */ }

    const save = () => {
        try {
            localStorage.setItem(key, root.style.getPropertyValue('--split') || '0.5');
        } catch { }
    };

    document.addEventListener('pointerdown', event => {
        const divider = event.target.closest?.('.split-divider');
        if (!divider) {
            return;
        }

        event.preventDefault();
        divider.setPointerCapture(event.pointerId);
        const area = divider.parentElement.getBoundingClientRect();

        const move = e => {
            root.style.setProperty('--split', clamp((e.clientX - area.left) / area.width).toFixed(3));
        };
        const stop = () => {
            divider.removeEventListener('pointermove', move);
            divider.removeEventListener('pointerup', stop);
            divider.removeEventListener('pointercancel', stop);
            save();
        };

        divider.addEventListener('pointermove', move);
        divider.addEventListener('pointerup', stop);
        divider.addEventListener('pointercancel', stop);
    });

    document.addEventListener('dblclick', event => {
        if (event.target.closest?.('.split-divider')) {
            root.style.setProperty('--split', '0.5');
            save();
        }
    });
})();
