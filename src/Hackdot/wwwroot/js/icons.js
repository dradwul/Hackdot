// Drag the desktop icons to another cell of the grid (a finger works too: the desktop never scrolls). A tap still
// opens the app; after a drag the click is swallowed. Where the icons go is decided and saved in .NET
// (DesktopIconService) – this only works out which cell the icon was dropped on.
(() => {
    const THRESHOLD = 8;
    const wideQuery = matchMedia('(min-width: 768px)');
    let dotnet = null;

    window.hackdotIcons = {
        subscribe: ref => { dotnet = ref; },
        isWide: () => wideQuery.matches,
    };

    // The cell under a point, kept inside the part of the grid that is on screen.
    const cellAt = (grid, cell, x, y) => {
        const box = grid.getBoundingClientRect();
        const style = getComputedStyle(grid);
        const size = cell.getBoundingClientRect();
        const gapX = parseFloat(style.columnGap) || 0;
        const gapY = parseFloat(style.rowGap) || 0;
        const left = box.left + parseFloat(style.paddingLeft);
        const top = box.top + parseFloat(style.paddingTop);
        const width = box.width - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
        const height = box.height - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom);
        const stepX = size.width + gapX;
        const stepY = size.height + gapY;
        const columns = Math.max(1, Math.floor((width + gapX) / stepX));
        const rows = Math.max(1, Math.floor((height + gapY) / stepY));
        const clamp = (value, count) => Math.min(count - 1, Math.max(0, value));

        return {
            column: clamp(Math.floor((x - left) / stepX), columns),
            row: clamp(Math.floor((y - top) / stepY), rows),
        };
    };

    const swallowNextClick = () => {
        const swallow = event => {
            event.stopPropagation();
            event.preventDefault();
        };
        window.addEventListener('click', swallow, { capture: true, once: true });
        setTimeout(() => window.removeEventListener('click', swallow, { capture: true }), 0);
    };

    document.addEventListener('pointerdown', event => {
        const icon = event.target.closest?.('.desktop-icon[data-icon]');
        if (!icon || !dotnet || event.button !== 0) {
            return;
        }

        const cell = icon.parentElement;
        const grid = cell.closest('.desktop-icons');
        const start = { x: event.clientX, y: event.clientY };
        const home = cell.getBoundingClientRect();
        // Where in the icon it was grabbed, so the drop uses the icon's centre rather than the finger.
        const offset = { x: home.left + home.width / 2 - start.x, y: home.top + home.height / 2 - start.y };
        let dragging = false;

        const move = e => {
            if (e.pointerId !== event.pointerId) {
                return;
            }

            const dx = e.clientX - start.x;
            const dy = e.clientY - start.y;
            if (!dragging) {
                if (Math.hypot(dx, dy) < THRESHOLD) {
                    return;
                }

                dragging = true;
                cell.classList.add('dragging');
            }

            cell.style.translate = `${dx}px ${dy}px`;
        };

        const end = e => {
            if (e.pointerId !== event.pointerId) {
                return;
            }

            document.removeEventListener('pointermove', move);
            document.removeEventListener('pointerup', end);
            document.removeEventListener('pointercancel', end);

            if (!dragging) {
                return;
            }

            swallowNextClick();
            const target = cellAt(grid, cell, e.clientX + offset.x, e.clientY + offset.y);
            cell.classList.remove('dragging');
            cell.style.translate = '';

            if (e.type === 'pointerup') {
                dotnet.invokeMethodAsync('Move', icon.dataset.icon, target.column, target.row, wideQuery.matches);
            }
        };

        document.addEventListener('pointermove', move);
        document.addEventListener('pointerup', end);
        document.addEventListener('pointercancel', end);
    });
})();
