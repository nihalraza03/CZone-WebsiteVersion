const errorSummary = document.querySelector('.validation-summary-errors');
if (errorSummary) {
    errorSummary.tabIndex = -1;
    errorSummary.focus();
}
document.querySelectorAll('.input-validation-error').forEach(input => input.setAttribute('aria-invalid', 'true'));
document.querySelectorAll('[data-password-toggle]').forEach(button => {
    const field = document.getElementById(button.getAttribute('aria-controls'));
    if (!field) return;
    const showLabel = button.getAttribute('aria-label');
    const setVisible = reveal => {
        field.type = reveal ? 'text' : 'password';
        button.setAttribute('aria-pressed', String(reveal));
        button.setAttribute('aria-label', reveal ? showLabel.replace('Show', 'Hide') : showLabel);
        button.querySelector('i').className = reveal ? 'bi bi-eye-slash' : 'bi bi-eye';
    };
    button.addEventListener('click', () => setVisible(field.type === 'password'));
    window.addEventListener('pageshow', () => setVisible(false));
    button.form?.addEventListener('submit', () => setVisible(false));
});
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
