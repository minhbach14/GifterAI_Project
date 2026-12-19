// Nút trái tim dùng chung cho thẻ AI và trang Khám phá.
(function () {
    'use strict';
    const app = window.GiftApp;
    const csrfToken = document.querySelector('meta[name="gifter-csrf"]').content;

    // product: { name, price, url, imageUrl, platform }. Trả về true nếu món quà đang được lưu.
    async function toggle(product) {
        const body = new FormData();
        for (const [name, value] of Object.entries(product)) {
            if (value != null && value !== '') body.append(name, value);
        }
        let response;
        try {
            response = await fetch('/Wishlist/Toggle', {
                method: 'POST', credentials: 'same-origin', headers: { 'X-Gifter-CSRF': csrfToken }, body
            });
        } catch {
            throw new Error('Bạn kiểm tra kết nối mạng và thử lại nhé.');
        }
        const result = await response.json().catch(() => null);
        if (!response.ok || !result) throw new Error(result?.message || 'Chưa thể lưu món quà. Bạn tải lại trang rồi thử lại nhé.');
        document.querySelectorAll('[data-wishlist-count]').forEach(badge => {
            badge.textContent = result.count;
            badge.hidden = result.count === 0;
        });
        app.toast(result.saved ? 'Đã lưu vào danh sách yêu thích.' : 'Đã bỏ khỏi danh sách yêu thích.');
        return result.saved;
    }

    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-wishlist-toggle]');
        if (!button || button.disabled) return;
        button.disabled = true;
        try {
            const { name, price, url, imageUrl, platform } = button.dataset;
            button.setAttribute('aria-pressed', String(await toggle({ name, price, url, imageUrl, platform })));
        } catch (error) {
            app.toast(error.message);
        } finally {
            button.disabled = false;
        }
    });

    app.wishlist = { toggle };
})();
