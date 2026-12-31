(() => {
    const latest = document.querySelector('#health-latest');
    const button = document.querySelector('#health-updates');
    const message = document.querySelector('#health-message');
    let paused = false, busy = false;

    const setPaused = (value, text) => {
        paused = value;
        button.textContent = paused ? 'Resume updates' : 'Pause updates';
        button.setAttribute('aria-pressed', String(paused));
        message.textContent = text;
    };
    const update = async () => {
        // Replacing the section would move keyboard focus or lose selected text, so wait until neither is inside it.
        const inUse = latest.contains(document.activeElement) || (String(getSelection()) && latest.contains(getSelection().anchorNode));
        if (paused || busy || document.hidden || inUse) return;
        busy = true;
        try {
            const response = await fetch(latest.dataset.url, { redirect: 'manual', signal: AbortSignal.timeout(9000) });
            if (response.type === 'opaqueredirect') { location.reload(); return; } // Signed out: show the sign-in page.
            if (!response.ok) throw new Error();
            const html = await response.text();
            if (!paused) latest.innerHTML = html;
        } catch {
            // Keep trying: a single lost request must not stop updates. The next good answer replaces this warning.
            if (latest.querySelector('[data-health-stale]')) return;
            const alert = document.createElement('div');
            alert.className = 'alert alert-warning';
            alert.setAttribute('role', 'alert');
            alert.dataset.healthStale = '';
            alert.textContent = 'The website stopped answering, so these figures are out of date. Trying again every 10 seconds.';
            latest.prepend(alert);
        } finally { busy = false; }
    };
    button.hidden = false;
    button.addEventListener('click', () => {
        setPaused(!paused, paused ? 'Updates resumed' : 'Updates paused');
        update();
    });
    setInterval(update, 10000);
})();
