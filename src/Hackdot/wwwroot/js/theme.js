// Light, dark or the same as the device. Loaded in <head>, before anything is drawn, so the page never flashes
// in the wrong theme. The game changes it from Settings (SettingsService).
(() => {
    const device = matchMedia('(prefers-color-scheme: light)');
    let choice = 'auto';

    try {
        choice = JSON.parse(localStorage.getItem('hackdot.settings.v1'))?.theme ?? 'auto';
    } catch {
        // Nothing saved, or storage is blocked: follow the device.
    }

    function show() {
        const theme = choice === 'light' || choice === 'dark' ? choice : device.matches ? 'light' : 'dark';
        document.documentElement.dataset.theme = theme;

        // The browser's own bars match the panel.
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', theme === 'light' ? '#d9cfc0' : '#35312d');
    }

    device.addEventListener('change', show);
    window.hackdotTheme = {
        set(theme) {
            choice = theme;
            show();
        },
    };
    show();
})();
