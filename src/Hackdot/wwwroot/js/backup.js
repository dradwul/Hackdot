// Settings → "Save to a file": hands the browser a file to download. It is made here and never sent anywhere.
window.hackdotBackup = {
    save: (name, text) => {
        const url = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
        const link = document.createElement('a');
        link.href = url;
        link.download = name;
        document.body.append(link);
        link.click();
        link.remove();
        // The browser needs a moment to start reading it.
        setTimeout(() => URL.revokeObjectURL(url), 60000);
    },
};
