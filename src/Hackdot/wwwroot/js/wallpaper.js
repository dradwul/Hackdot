// The player's own wallpaper: an image picked from the device (a plain file picker – no permissions), scaled down
// and kept in this browser's IndexedDB (localStorage is too small for images). It never leaves the device.
// While one is set, <html> has the class has-wallpaper and the CSS variable --wallpaper-image.
(() => {
    const DB = 'hackdot';
    const STORE = 'wallpaper';
    const KEY = 'current';
    const MAX_SIDE = 2560;
    const root = document.documentElement;
    let url = null;
    let dotnet = null;

    const open = () => new Promise((resolve, reject) => {
        const request = indexedDB.open(DB, 1);
        request.onupgradeneeded = () => request.result.createObjectStore(STORE);
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });

    const run = async (mode, action) => {
        const db = await open();
        try {
            return await new Promise((resolve, reject) => {
                const store = db.transaction(STORE, mode).objectStore(STORE);
                const request = action(store);
                request.onsuccess = () => resolve(request.result);
                request.onerror = () => reject(request.error);
            });
        } finally {
            db.close();
        }
    };

    const show = blob => {
        if (url) {
            URL.revokeObjectURL(url);
            url = null;
        }

        if (blob) {
            url = URL.createObjectURL(blob);
            root.style.setProperty('--wallpaper-image', `url("${url}")`);
            root.classList.add('has-wallpaper');
        } else {
            root.style.removeProperty('--wallpaper-image');
            root.classList.remove('has-wallpaper');
        }
    };

    const notify = (failed = false) => dotnet?.invokeMethodAsync('OnChanged', !!url, failed);

    // At most MAX_SIDE pixels on the longest side, as a JPEG – a photo straight off a phone can be 10+ MB.
    const shrink = async file => {
        const bitmap = await createImageBitmap(file);
        const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height));
        const canvas = document.createElement('canvas');
        canvas.width = Math.round(bitmap.width * scale);
        canvas.height = Math.round(bitmap.height * scale);
        canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height);
        bitmap.close?.();
        return await new Promise((resolve, reject) =>
            canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error('encode')), 'image/jpeg', 0.85));
    };

    const use = async file => {
        try {
            const blob = await shrink(file);
            await run('readwrite', store => store.put(blob, KEY));
            show(blob);
            notify();
        } catch (error) {
            console.warn('Hackdot: could not use that image as wallpaper', error);
            notify(true);
        }
    };

    window.hackdotWallpaper = {
        subscribe: ref => { dotnet = ref; },
        has: () => !!url,

        // Opens the device's file picker; a chosen image becomes the wallpaper.
        pick: () => {
            const input = document.createElement('input');
            input.type = 'file';
            input.accept = 'image/*';
            input.addEventListener('change', () => {
                if (input.files?.[0]) {
                    use(input.files[0]);
                }
            });
            input.click();
        },

        reset: async () => {
            try {
                await run('readwrite', store => store.delete(KEY));
            } catch { }
            show(null);
            notify();
        },
    };

    // Put back the saved wallpaper when the game starts.
    run('readonly', store => store.get(KEY))
        .then(blob => {
            if (blob) {
                show(blob);
                notify();
            }
        })
        .catch(() => { /* IndexedDB blocked (private mode): the default wallpaper stays */ });
})();
