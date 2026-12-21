(function () {
    'use strict';
    const app = window.GiftApp;
    const endpoints = document.getElementById('main-content').dataset;
    const csrfToken = document.querySelector('meta[name="gifter-csrf"]').content;
    const occasions = {
        'just-because': 'Chỉ vì muốn tặng',
        birthday: 'Sinh nhật',
        anniversary: 'Kỷ niệm',
        thanks: 'Lời cảm ơn',
        graduation: 'Tốt nghiệp',
        holiday: 'Lễ / Tết'
    };

    async function post(url, request) {
        const controller = new AbortController();
        const timer = setTimeout(() => controller.abort(), app.config.requestTimeoutMs);
        try {
            const response = await fetch(url, {
                method: 'POST',
                credentials: 'same-origin',
                headers: { 'Content-Type': 'application/json', 'X-Gifter-CSRF': csrfToken },
                body: JSON.stringify(request),
                signal: controller.signal
            });
            if (response.status === 429) {
                throw new Error('Gifter đang nhận nhiều yêu cầu. Bạn đợi một chút rồi thử lại nhé.');
            }
            if (!response.ok) {
                const problem = await response.json().catch(() => null);
                const error = new Error(problem?.message || (response.status === 401 ? 'Bạn cần đăng nhập để sử dụng AI.' : response.status === 400
                    ? 'Yêu cầu chưa hợp lệ. Bạn tải lại trang rồi thử lại nhé.'
                    : 'Chưa thể kết nối với Gifter. Bạn thử lại nhé.'));
                error.status = response.status;
                throw error;
            }
            return response.status === 204 ? null : await response.json();
        } catch (error) {
            if (error.name === 'AbortError') throw new Error('Yêu cầu mất nhiều thời gian. Vui lòng thử lại.');
            if (error instanceof TypeError) throw new Error('Bạn kiểm tra kết nối mạng và thử lại nhé.');
            throw error;
        } finally {
            clearTimeout(timer);
        }
    }

    function validateProducts(data) {
        if (!Array.isArray(data?.products) || data.products.some(product => !product
            || typeof product.id !== 'string' || typeof product.name !== 'string'
            || (product.price !== null && (!Number.isFinite(product.price) || product.price < 0)) || product.currency !== 'VND'
            || !Array.isArray(product.keywords) || typeof product.description !== 'string'
            || !app.safeURL(product.purchaseUrl)
            || (product.offers != null && (!Array.isArray(product.offers) || product.offers.some(offer => !offer
                || typeof offer.platform !== 'string' || typeof offer.name !== 'string'
                || !Number.isFinite(offer.price) || offer.price <= 0 || !app.safeURL(offer.url)))))) {
            throw new Error('Thông tin sản phẩm chưa hợp lệ. Vui lòng thử lại.');
        }
        return data;
    }

    async function historyRequest(path = '', method = 'GET', body) {
        const response = await fetch(endpoints.historyUrl + path, {
            method, credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', 'X-Gifter-CSRF': csrfToken },
            ...(body === undefined ? {} : { body: JSON.stringify(body) })
        });
        if (!response.ok || (response.redirected && response.status === 200)) {
            const error = await response.json().catch(() => null);
            throw new Error(error?.message || 'Không tải được lịch sử. Vui lòng đăng nhập hoặc thử lại.');
        }
        if (response.status === 204) return null;
        if (!response.headers.get('content-type')?.includes('json')) {
            throw new Error('Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.');
        }
        return response.json();
    }

    app.service = {
        occasions,
        historyList: () => historyRequest(),
        historyBalance: () => historyRequest('/balance'),
        historyRead: id => historyRequest('/' + encodeURIComponent(id)),
        historyRename: (id, title) => historyRequest('/' + encodeURIComponent(id) + '/rename', 'POST', { title }),
        historyDelete: id => historyRequest('/' + encodeURIComponent(id), 'DELETE'),
        async find(request) {
            const data = validateProducts(await post(endpoints.findUrl, request));
            if (typeof data.profile?.recipientLabel !== 'string' || !data.profile.budget
                || typeof data.message?.id !== 'string' || typeof data.message.content !== 'string'
                || !Array.isArray(data.ideas) || !Array.isArray(data.questions)) {
                throw new Error('Phản hồi từ Gifter chưa đầy đủ. Vui lòng thử lại.');
            }
            return data;
        },
        async refine(request) {
            return validateProducts(await post(endpoints.refineUrl, request));
        },
        feedback(request) {
            return post(endpoints.feedbackUrl, request);
        }
    };
})();
