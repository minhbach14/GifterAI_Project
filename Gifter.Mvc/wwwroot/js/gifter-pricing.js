(() => {
    const dialog = document.getElementById('gp-plan-dialog');
    if (!dialog || typeof dialog.showModal !== 'function') return;
    const title = document.getElementById('gp-dialog-title');
    const price = document.getElementById('gp-dialog-price');
    const credits = document.getElementById('gp-dialog-credits');
    if (!title || !price || !credits) return;
    let trigger;
    document.querySelectorAll('.gp-plan-cta[data-plan-id]').forEach(link => {
        link.addEventListener('click', event => {
            if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            trigger = link;
            title.textContent = link.dataset.planName;
            price.textContent = link.dataset.planPrice;
            credits.textContent = `${link.dataset.planCredits} lượt AI`;
            dialog.showModal();
        });
    });
    dialog.addEventListener('close', () => trigger?.focus());
})();
