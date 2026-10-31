document.querySelectorAll('form[data-prevent-double-submit]').forEach(form => {
    form.addEventListener('submit', () => {
        form.querySelectorAll('button[type="submit"]').forEach(button => {
            button.disabled = true;
            button.setAttribute('aria-busy', 'true');
        });
        const status = form.querySelector('.form-status');
        if (status) status.textContent = 'Submitting…';
    });
});
window.addEventListener('pageshow', () => {
    document.querySelectorAll('form[data-prevent-double-submit] button[aria-busy="true"]').forEach(button => {
        button.disabled = false;
        button.removeAttribute('aria-busy');
    });
});
