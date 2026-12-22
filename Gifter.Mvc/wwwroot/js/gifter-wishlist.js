(() => {
    'use strict';
    const config = document.querySelector('[data-wishlist-config]');
    if (!config) return;
    const customer = config.dataset.customer === 'true';
    const token = document.querySelector('meta[name="gifter-csrf"]')?.content;
    const page = document.querySelector('[data-wishlist-page]');
    const toastBox = document.getElementById('wishlist-toast');
    let toastTimer, keys = new Set(), busy = false, initialized = false, loading = null;

    function toast(message) {
        if (!toastBox) return;
        clearTimeout(toastTimer);
        toastBox.hidden = false;
        toastBox.textContent = message;
        toastTimer = setTimeout(() => { toastBox.hidden = true; }, 4200);
    }
    function key(offer) {
        try {
            const url = new URL(offer.url);
            url.hash = '';
            return offer.platform.trim().toLowerCase() + '|' + url.href;
        } catch { return ''; }
    }
    function read(button) {
        try { return JSON.parse(button.dataset.wishlistOffer); }
        catch { return null; }
    }
    function syncButtons() {
        document.querySelectorAll('[data-wishlist-offer]').forEach(button => {
            const offer = read(button);
            if (!offer) return;
            const saved = page && !initialized ? true : keys.has(key(offer));
            button.setAttribute('aria-pressed', String(saved));
            button.setAttribute('aria-label', (saved ? 'Bỏ lưu ' : 'Lưu ') + offer.name);
            button.title = saved ? 'Bỏ lưu' : 'Lưu yêu thích';
            button.disabled = busy || (customer && !initialized && !!loading);
        });
        document.querySelectorAll('[data-wishlist-clear]').forEach(b => b.disabled = busy);
    }
    function updatePage() {
        if (!page) return;
        const grid = page.querySelector('[data-wishlist-grid]');
        const cards = [...grid.querySelectorAll('[data-wishlist-card]')];
        const platform = page.querySelector('[data-wishlist-filter]').value;
        const order = page.querySelector('[data-wishlist-sort]').value;
        cards.sort((a, b) => {
            if (order === 'asc') return Number(a.dataset.price) - Number(b.dataset.price);
            if (order === 'desc') return Number(b.dataset.price) - Number(a.dataset.price);
            return Number(b.dataset.date) - Number(a.dataset.date);
        });
        let shown = 0;
        for (const card of cards) {
            card.hidden = !!platform && card.dataset.platform !== platform;
            if (!card.hidden) shown++;
            grid.append(card);
        }
        page.querySelector('[data-wishlist-total]').textContent = cards.length + ' sản phẩm đã lưu';
        page.querySelector('[data-wishlist-toolbar]').hidden = !cards.length;
        page.querySelector('[data-wishlist-empty]').hidden = !!cards.length;
        page.querySelector('[data-wishlist-no-match]').hidden = !cards.length || !!shown;
        page.querySelector('[data-wishlist-note]').hidden = !cards.length;
    }
    function applyState(result) {
        keys = new Set(result.items.map(key).filter(Boolean));
        initialized = true;
        document.querySelectorAll('.wishlist-nav-count').forEach(el => {
            el.textContent = result.count;
        });
        document.querySelectorAll('.wishlist-nav-link').forEach(el => {
            el.setAttribute('aria-label', 'Yêu thích: ' + result.count + ' sản phẩm');
        });
        if (page) {
            // Nếu phiên đã hết hạn hoặc món đã bị xóa ở tab khác, bỏ thẻ cũ.
            page.querySelectorAll('[data-wishlist-card]').forEach(card => {
                const offer = read(card.querySelector('[data-wishlist-offer]'));
                if (!offer || !keys.has(key(offer))) card.remove();
            });
            updatePage();
        }
        syncButtons();
    }
    async function request(url, payload) {
        const headers = { 'X-Requested-With': 'XMLHttpRequest', 'Accept': 'application/json' };
        const options = { credentials: 'same-origin', cache: 'no-store', headers };
        if (payload !== undefined) {
            if (!token) throw new Error('Thiếu mã xác thực. Vui lòng tải lại trang.');
            options.method = 'POST';
            headers['Content-Type'] = 'application/json';
            headers['X-Gifter-CSRF'] = token;
            options.body = JSON.stringify(payload);
        }
        const response = await fetch(url, options);
        if (response.redirected || response.status === 401 || response.status === 403) {
            const error = new Error('Phiên đăng nhập không còn hợp lệ.');
            error.login = true;
            throw error;
        }
        if (!(response.headers.get('content-type') || '').includes('application/json'))
            throw new Error('Không thể xác nhận kết quả. Vui lòng tải lại trang để kiểm tra.');
        const result = await response.json();
        if (!response.ok || !result.success || !Array.isArray(result.items))
            throw new Error(result.message || 'Không thể cập nhật danh sách.');
        return result;
    }
    function loadState() {
        if (loading) return loading;
        loading = request(config.dataset.stateUrl)
            .then(applyState)
            .finally(() => { loading = null; syncButtons(); });
        syncButtons();
        return loading;
    }
    function login() {
        if (window.confirm('Bạn cần đăng nhập tài khoản khách hàng để lưu quà. Đăng nhập ngay?')) {
            const url = new URL(config.dataset.loginUrl, location.href);
            url.searchParams.set('returnUrl', location.pathname + location.search);
            location.assign(url.href);
        }
    }
    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-wishlist-offer], [data-wishlist-clear]');
        if (!button) return;
        event.preventDefault();
        if (!customer) {
            if (config.dataset.signedIn === 'true') toast('Chức năng chỉ dành cho khách hàng.');
            else login();
            return;
        }
        if (busy) return;
        const clear = button.hasAttribute('data-wishlist-clear');
        const offer = clear ? null : read(button);
        if (!clear && !offer) return;
        if (clear && !window.confirm('Xóa tất cả sản phẩm yêu thích?')) return;
        busy = true;
        syncButtons();
        try {
            if (!initialized || loading) await loadState();
            // Trên trang Wishlist, nút trái tim luôn là bỏ lưu.
            const result = clear
                ? await request(config.dataset.clearUrl, {})
                : await request(config.dataset.setUrl, { ...offer, saved: page ? false : !keys.has(key(offer)) });
            applyState(result);
            toast(result.message);
        } catch (error) {
            initialized = false; // Không đoán trạng thái sau lỗi mạng; thử đọc lại trước lần bấm tiếp.
            if (error.login) login();
            else toast(error.message || 'Không thể xác nhận kết quả. Hãy kiểm tra lại.');
        } finally {
            busy = false;
            syncButtons();
        }
    });
    // Gift Advisor render thẻ động sau API, tự cập nhật trạng thái trái tim.
    const observer = new MutationObserver(() => syncButtons());
    observer.observe(document.body, { childList: true, subtree: true });
    if (page) {
        page.querySelector('[data-wishlist-filter]').addEventListener('change', updatePage);
        page.querySelector('[data-wishlist-sort]').addEventListener('change', updatePage);
        updatePage();
    }
    if (customer) loadState().catch(() => { initialized = false; syncButtons(); });
    else syncButtons();
    addEventListener('pageshow', event => {
        if (event.persisted && customer) loadState().catch(() => { initialized = false; });
    });
})();
