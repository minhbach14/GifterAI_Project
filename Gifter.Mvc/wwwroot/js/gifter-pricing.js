(() => {
    const dialog = document.getElementById('gp-plan-dialog');
    if (!dialog || typeof dialog.showModal !== 'function') return;
    const title = document.getElementById('gp-dialog-title');
    const price = document.getElementById('gp-dialog-price');
    const credits = document.getElementById('gp-dialog-credits');
    if (!title || !price || !credits) return;
    const cartForm = document.getElementById('gp-cart-form');
    const note = document.getElementById('gp-dialog-note');
    let trigger;
    document.querySelectorAll('.gp-plan-cta[data-plan-id]').forEach(link => {
        link.addEventListener('click', event => {
            if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            trigger = link;
            title.textContent = link.dataset.planName;
            price.textContent = link.dataset.planPrice;
            credits.textContent = `${link.dataset.planCredits} lượt AI`;
            // Gói miễn phí dùng trực tiếp, không cần thêm vào giỏ.
            const paid = link.dataset.planPaid === 'true';
            cartForm.hidden = !paid;
            cartForm.elements.packageId.value = link.dataset.planId;
            note.textContent = paid
                ? 'Thêm gói vào giỏ để chọn số lượng. Thanh toán chưa được mở nên bạn chưa bị trừ tiền.'
                : 'Gói trải nghiệm miễn phí, bạn có thể dùng ngay mà không cần mua.';
            dialog.showModal();
        });
    });
    dialog.addEventListener('close', () => trigger?.focus());
})();
