// IIFE
(function () {
    'use strict';
    const app = window.GiftApp, $ = id => document.getElementById(id), esc = app.escapeHTML;

    const initialSaved = app.storage.get('saved', []);
    const artwork = $('main-content').dataset;
    const signedIn = artwork.historyEnabled === 'true';
    const isCustomer = artwork.customer === 'true';
    const draftKey = 'gifter:auth-draft:v1';
    let guestDraft = null;
    function showGate(id) {
        const dialog = $(id);
        if (dialog && !dialog.open) dialog.showModal();
    }
    function handleAiError(id, error) {
        showError(id, error);
        if (error.status === 401) showGate('gift-auth-dialog');
        if (error.status === 402) { showGate('gift-credit-dialog'); refreshBalance(); }
    }
    // Chỉ giữ nháp Describe/Guide trong tab hiện tại khi người dùng chọn đăng nhập/đăng ký.
    document.querySelectorAll('[data-keep-draft]').forEach(link => link.addEventListener('click', () => {
        try {
            if (guestDraft) sessionStorage.setItem(draftKey, JSON.stringify({ input: guestDraft, at: Date.now() }));
        } catch { /* Không chặn đăng nhập nếu trình duyệt không cho lưu nháp. */ }
    }));
    $('guest-credit')?.addEventListener('click', () => showGate('gift-auth-dialog'));

    const state = {
        mode: 'describe',
        busy: false,
        conversationId: app.id('conversation'),
        profile: null,
        products: [],
        questions: [],
        filters: {},

        saved: new Set(Array.isArray(initialSaved) ? initialSaved : []),
        lastMessageId: null,
        pendingFind: null,
        pendingRefine: null
    };
    
    // Sample Prompt
    const examples = {
        mom: 'Mình muốn tặng quà sinh nhật cho mẹ, 55 tuổi. Mẹ thích làm vườn, uống trà và thư giãn ở nhà. Ngân sách dưới 500k.',
        partner: 'Tìm quà kỷ niệm cho người yêu, 25 tuổi. Bạn ấy thích âm nhạc, đọc sách và những món quà có ý nghĩa. Ngân sách 700k.',
        friend: 'Mình muốn tặng quà tốt nghiệp cho bạn thân, 22 tuổi, thích viết nhật ký và những món đồ sáng tạo. Ngân sách dưới 300k.'
    };


    // Switch Describe / Guide composer
    function switchTab(mode, focus = false) {
        state.mode = mode;
        for (const name of ['describe', 'guide']) {
            const active = name === mode;
            $('tab-' + name).classList.toggle('active', active);
            $('tab-' + name).setAttribute('aria-selected', String(active));
            $('tab-' + name).tabIndex = active ? 0 : -1;
            $('panel-' + name).hidden = !active;
        }
        $('form-error').hidden = true;
        if (focus) $('tab-' + mode).focus();
    }
    ['describe', 'guide'].forEach(mode => {
        $('tab-' + mode).addEventListener('click', () => switchTab(mode));
        $('tab-' + mode).addEventListener('keydown', event => {
            if (['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) {
                event.preventDefault();
                switchTab(event.key === 'Home' ? 'describe' : event.key === 'End' ? 'guide' : mode === 'describe' ? 'guide' : 'describe', true
                );
            }
        });
    });

    // Điền gợi ý mẫu (Quà cho mẹ/ người yêu/ bạn bè)
    document.querySelectorAll('[data-example]').forEach(button => button.addEventListener('click', () => {
        if (state.busy) return;
        switchTab('describe');
        $('gift-prompt').value = examples[button.dataset.example];
        $('gift-prompt').focus();
    }));

    // Trang Khám phá mở trang chủ với ?prompt=...: điền sẵn, người dùng tự bấm gửi.
    const presetPrompt = new URLSearchParams(location.search).get('prompt')?.trim();
    if (presetPrompt) {
        $('gift-prompt').value = presetPrompt.slice(0, $('gift-prompt').maxLength);
        history.replaceState(null, '', location.pathname);
        $('gift-prompt').focus();
    }

    function busy(value, kind = 'find') {
        state.busy = value;
        $('find-gifts').disabled = value;
        $('refine-button').disabled = value || !state.questions.length;
        $('reset-refine').disabled = value;
        $('new-search').disabled = value;
        $('clear-filters').disabled = value;

        $('gift-form').setAttribute('aria-busy', String(value && kind === 'find'));
        $('find-gifts').classList.toggle('is-loading', value && kind === 'find');
        $('find-gifts').querySelector('.button-label').textContent = value && kind === 'find' ? 'Gifter đang tìm kiếm...' : 'Tìm ý tưởng';
        $('product-grid').setAttribute('aria-busy', String(value));
        $('refine-button').innerHTML = value && kind === 'refine' ? `${app.icon('clock')} Đang tinh chỉnh…` : `${app.icon('sparkles')} Lọc gợi ý ${app.icon('arrow-right')}`;
    }

    function productImage(product, className) {
        const index = Number.isInteger(product.imageIndex) && product.imageIndex >= 0 && product.imageIndex <= 8
            ? product.imageIndex : 3;
        const position = `${(index % 3) * 50}% ${Math.floor(index / 3) * 50}%`;
        const image = app.safeURL(product.imageUrl);
        return `<div class="${className} gift-art" style="background-position:${position}" aria-hidden="true">
            ${image ? `<img class="merchant-photo" src="${esc(image)}" alt="" loading="lazy" referrerpolicy="no-referrer">` : ''}
            ${className === 'product-image' ? '<span class="illustration-label">Ảnh minh họa</span>' : ''}
        </div>`;
    }

    document.addEventListener('load', event => {
        if (event.target.matches?.('img.merchant-photo') && event.target.naturalWidth > 0) {
            event.target.parentElement.classList.add('has-merchant-photo');
        }
    }, true);

    function priceText(product) {
        return product.price == null ? 'Chưa có giá' : app.money(product.price);
    }

    function appendMessages(prompt, response) {
        const user = document.createElement('article');
        user.className = 'message message-user';
        user.textContent = prompt;

        const assistant = document.createElement('article');
        assistant.className = 'message message-assistant';
        const avatar = artwork.avatarUrl
            ? `<img src="${esc(artwork.avatarUrl)}" alt="">`
            : app.icon('sparkles');
        const featured = response.products[0];
        const ideas = response.ideas.map(idea => {
            const product = response.products.find(p => p.id === idea.productId);
            return product ? `<li><strong>${esc(product.ideaName || product.name)}</strong> · ${esc(idea.reason)}</li>` : '';
        }).join('');
        assistant.innerHTML = `
            <div class="bot-avatar" aria-hidden="true">${avatar}</div>
            <div>
                <div class="bot-name">Gifter <span>Gemini</span></div>
                <p class="assistant-text">${esc(response.message.content)}</p>
                ${ideas ? `<ol class="gift-ideas">${ideas}</ol>` : ''}
                ${featured ? `
                <div class="featured-gift">
                    ${productImage(featured, 'featured-image')}
                    <div>
                        <span class="eyebrow">MỘT GỢI Ý ĐÁNG BẮT ĐẦU</span>
                        <h3>${esc(featured.name)}</h3>
                        <span class="featured-price">${priceText(featured)}</span>
                    </div>
                </div>
                ` : ''}
                <div class="feedback" data-message-id="${esc(response.message.id)}">
                    <span>Gợi ý này có giúp ích cho bạn?</span>
                    <button type="button" data-rating="useful" aria-pressed="false">
                        ${app.icon('thumb-up')} Useful · Hữu ích
                    </button>
                    <button type="button" data-rating="unhelpful" aria-pressed="false">
                        ${app.icon('thumb-down')} Unhelpful · Chưa hữu ích
                    </button>
                </div>
            </div>`;
        $('conversation').append(user, assistant);
    }

    // Hiển thị thông báo lỗi
    function showError(id, error) {
        $(id).textContent = error.message || 'Đã có lỗi xảy ra. Bạn thử lại nhé.';
        $(id).hidden = false;
    }

    // Chuyển lựa chọn ở tab Guide thành văn bản 
    function guidePrompt(g) {
        const recipient = $('recipient').selectedOptions[0].textContent;
        const age = g.age ? $('age').selectedOptions[0].textContent : '';
        const budget = $('budget').selectedOptions[0].textContent;
        return `Mình muốn tìm quà cho ${recipient.toLowerCase()}${age ? ', ' + age : ''}. Dịp: ${app.service.occasions[g.occasion]}. Ngân sách: ${budget.toLowerCase()}.${g.details ? ' ' + g.details : ''}`;

    }
    
    // Xử lý tìm quà 
    $('gift-form').addEventListener('submit', async event => {
        event.preventDefault();
        if (state.busy) return;
        $('form-error').hidden = true;
        let prompt = $('gift-prompt').value.trim(), guide = null;
        if (state.mode === 'describe' && prompt.length < 8) { showError('form-error', new Error('Bạn kể thêm một chút nhé - ít nhất 8 ký tự về người nhận, sở thích hoặc dịp tặng.')); $('gift-prompt').focus(); return; }
        if (state.mode === 'guide') {
            if (!$('recipient').value) { showError('form-error', new Error('Bạn chọn người nhận quà trước nhé.')); $('recipient').focus(); return; }
            guide = { recipient: $('recipient').value, age: $('age').value, occasion: $('occasion').value, budget: $('budget').value, details: $('more-about').value.trim() }; prompt = guidePrompt(guide);
        }
        const input = { mode: state.mode, prompt, guide };
        guestDraft = input;
        if (!signedIn) { showGate('gift-auth-dialog'); return; }
        if (!isCustomer) {
            showError('form-error', new Error('Hãy dùng tài khoản khách hàng để tìm quà bằng AI.'));
            return;
        }
        const inputKey = JSON.stringify(input);
        if (state.pendingFind?.inputKey !== inputKey) {
            state.pendingFind = { inputKey, id: app.id('req') };
        }
        const request = {
            requestId: state.pendingFind.id, conversationId: state.conversationId,
            previousMessageId: state.lastMessageId, userInput: input
        };
        busy(true);
        try {
            const response = await app.service.find(request);
            state.profile = response.profile;
            state.products = response.products;
            state.questions = response.questions;
            state.filters = {};
            state.lastMessageId = response.message.id;
            state.pendingFind = null;
            state.pendingRefine = null;
            guestDraft = null;
            refreshHistory();
            refreshBalance();
            $('assistant-mode').textContent = 'Gợi ý với Gemini';
            document.body.classList.add('has-results');
    
            const conversation = $('conversation-shell');
            const results = $('results-section');
    
            // Hiển thị khu vực kết quả
            conversation.hidden = false;
            results.hidden = false;
    
            // Render nội dung trước khi chạy hiệu ứng
            appendMessages(prompt, response);
            renderQuestions();
    
            $('sort-products').value = 'relevance';
            renderProducts();
    
            $('gift-prompt').value = '';
            $('gift-prompt').placeholder =
                'Kể thêm về họ, hoặc bắt đầu một món quà mới…';
    
            $('refine-error').hidden = true;
    
            // Chờ trình duyệt cập nhật giao diện
            requestAnimationFrame(() => {
                conversation.classList.add('is-visible');
    
                requestAnimationFrame(() => {
                    results.classList.add('is-visible');
                });
            });
    
            // Cuộn trang mượt đến phần hội thoại
            app.scrollTo(conversation);
        } catch (error) { handleAiError('form-error', error); }
        finally { busy(false); }
    });
    function renderQuestions() {
        const hasQuestions = state.questions.length > 0;
        $('no-refine-questions').hidden = hasQuestions;
        $('refine-button').hidden = !hasQuestions;
        $('reset-refine').hidden = !hasQuestions;
        $('refine-questions').innerHTML = state.questions.map(q => `
        <fieldset class="refine-question">
            <legend>${esc(q.question)}</legend>
            <div class="refine-options">
                ${q.options.map((option, index) => `
                    <label class="choice">
                        <input 
                            type="radio" 
                            name="${esc(q.id)}" 
                            value="${esc(option.value)}" 
                            ${index === 0 ? 'checked' : ''}
                        >
                        <span>${esc(option.label)}</span>
                    </label>
                `).join('')}
            </div>
        </fieldset>
    `).join('');
    }

    // Lưới gợi ý quà tặng
    function renderProducts() {
        const products = [...state.products];
        const order = $('sort-products').value;
        if (order === 'price-asc') products.sort((a, b) => (a.price ?? Infinity) - (b.price ?? Infinity));
        if (order === 'price-desc') products.sort((a, b) => (b.price ?? -Infinity) - (a.price ?? -Infinity));
        $('results-title').textContent = `Gửi yêu thương đến ${state.profile.recipientLabel}`
        const budget = state.profile.budget;
        $('results-subtitle').textContent = `${app.service.occasions[state.profile.occasion] || 'Một dịp đặc biệt'} · ${app.budgetLabel(budget)}`
        $('result-count').textContent = `${products.length} ý tưởng quà tặng${Object.values(state.filters).some(v => v !== 'any') ? ' · Đã tinh chỉnh' : ''}`;
        $('empty-results').hidden = products.length > 0;
        $('clear-filters').hidden = !Object.values(state.filters).some(value => value !== 'any');
        $('merchant-note').hidden = !products.length;
        $('merchant-description').textContent = products.some(product => product.linkType === 'product')
            ? 'Giá tham khảo từ các sàn tại lúc tra cứu, có thể là giá thấp nhất của một biến thể. Hãy kiểm tra lại giá, biến thể, tồn kho và phí vận chuyển tại nơi bán. Một số liên kết có thể là link tiếp thị liên kết.'
            : 'Các thẻ là ý tưởng của Gemini. Nút tìm trên sàn mở kết quả tìm kiếm theo món quà.';
        const grid = $('product-grid');
        grid.replaceChildren(...products.map((product, index) => app.productCard.render(product, {
            featured: index === 0 && order === 'relevance',
            saved: state.saved.has(product.id),
            imageHtml: productImage(product, 'product-image')
        })));
        app.hydrateIcons(grid);
    }
    // Sắp xếp gợi ý
    $('sort-products').addEventListener('change', () => { if (state.profile) renderProducts(); });
    // Lưu / Bỏ gợi ý yêu thích
    $('product-grid').addEventListener('click',event => {
        const button = event.target.closest('[data-save]');
        if (!button) return;
        const id = button.dataset.save;
        state.saved.has(id) ? state.saved.delete(id) : state.saved.add(id);

        const saved = app.storage.set('saved', [...state.saved]);
        renderProducts();
        // Render lại sẽ thay thế các nút cũ, khôi phục tiêu điểm bàn phím về đúng sản phẩm đó.
        [...$('product-grid').querySelectorAll('[data-save]')].find(el => el.dataset.save === id)?.focus({ preventScroll: true });
        app.toast(saved ? (state.saved.has(id) ? 'Đã lưu món quà trên trình duyệt này.' : 'Đã bỏ lưu món quà.') : 'Trình duyệt không cho lưu. Lựa chọn chỉ giữ trong phiên này.');
    });

    // Lưu đánh giá cho đúng câu trả lời đang được chọn.
    $('conversation').addEventListener('click', async event => {
        const button = event.target.closest('[data-rating]');
        if (!button || button.disabled) return;
        const group = button.closest('.feedback');
        const buttons = [...group.querySelectorAll('button')];
        const rating = button.getAttribute('aria-pressed') === 'true' ? null : button.dataset.rating;
        buttons.forEach(element => { element.disabled = true; });
        try {
            await app.service.feedback({
                conversationId: state.conversationId,
                messageId: group.dataset.messageId, rating
            });
            buttons.forEach(element => element.setAttribute('aria-pressed', String(element.dataset.rating === rating)));
            app.toast(rating ? 'Cảm ơn bạn! Gifter đã lưu đánh giá.' : 'Đã gỡ đánh giá.');
        } catch (error) {
            app.toast(error.message);
        } finally {
            buttons.forEach(element => { element.disabled = false; });
            if (button.isConnected) button.focus({ preventScroll: true });
        }
    });

    // Nút lọc lại gợi ý - Refine
    async function refine(reset=false) {
        if (state.busy || !state.profile) return;
        $('refine-error').hidden = true;
        const filters = reset ? {} : Object.fromEntries(new FormData($('refine-form')));
        const key = JSON.stringify([state.conversationId, state.lastMessageId, filters]);
        if (state.pendingRefine?.key !== key) state.pendingRefine = { key, id: app.id('refine') };
        const request = { conversationId: state.conversationId, messageId: state.lastMessageId,
            filters, requestId: state.pendingRefine.id };
        busy(true,'refine');
        try {

            const response = await app.service.refine(request);
            state.products = response.products;
            state.pendingRefine = null;
            refreshBalance();
            state.filters = filters;
            if (reset) $('refine-form').reset();
            renderProducts(); 
            // Không gọi appendMessages() ở đây -> refine() chỉ để cập nhật lại kết quả
            app.toast(reset ? 'Đã đặt lại các lựa chọn tinh chỉnh.' : 'Đã cập nhật danh sách quà tặng.');
            if (matchMedia('(max-width:700px)').matches) app.scrollTo($('results-title'));
        }
        catch (error) { handleAiError('refine-error', error); }
        finally { busy(false, 'refine'); }
    }
    $('refine-form').addEventListener('submit', event => {
        event.preventDefault();
        refine();
    });
    $('reset-refine').addEventListener('click', () => refine(true));
    $('clear-filters').addEventListener('click', () => refine(true));

    // Thu gọn bộ lọc giao diện mobile
    const refineToggle = document.createElement('button');
    refineToggle.type = 'button';
    refineToggle.className = 'refine-toggle';
    refineToggle.setAttribute('aria-label', 'Mở các lựa chọn tinh chỉnh');
    refineToggle.setAttribute('aria-controls', 'refine-form');
    refineToggle.setAttribute('aria-expanded', 'false');
    refineToggle.textContent = '+';
    document.querySelector('.refine-heading').append(refineToggle);
    refineToggle.addEventListener('click', () => {
        const open = document.querySelector('.refine-sidebar').classList.toggle('expanded');
        refineToggle.setAttribute('aria-expanded', String(open));
        refineToggle.setAttribute('aria-label', open ? 'Thu gọn các lựa chọn tinh chỉnh' : 'Mở các lựa chọn tinh chỉnh');
        refineToggle.textContent = open ? '-' : '+';
    });

    // Bắt đầu đoạn chat mới
    $('new-search').addEventListener('click', () => {
        if (state.busy) return;
        state.conversationId = app.id('conversation');
        state.profile = null;
        state.products = [];
        state.questions = [];
        state.filters = {};
        state.lastMessageId = null;
        state.pendingFind = null;
        state.pendingRefine = null;
        $('conversation').replaceChildren();
        $('conversation-shell').hidden = true;
        $('results-section').hidden = true;
        document.body.classList.remove('has-results');
        $('gift-form').reset();
        switchTab('describe');
        $('gift-prompt').placeholder = 'Kể về người bạn muốn tặng quà, sở thích và ngân sách của bạn…';
        app.scrollTo($('find-a-gift'));
        $('gift-prompt').focus({ preventScroll: true });
    });

    // Lịch sử: dữ liệu tải từ SQLite theo tài khoản đang xác thực.
    async function refreshBalance() {
        const target = $('ai-balance');
        if (!target) return;
        try {
            const balance = await app.service.historyBalance();
            target.textContent = `${balance.credits} credits`;
        } catch { target.textContent = 'Xem credits'; }
    }

    const drawer = $('chat-history');
    const historyToggle = $('history-toggle');
    function openDrawer() {
        if (!drawer || drawer.open) return;
        drawer.showModal();
        refreshHistory();
    }
    historyToggle?.addEventListener('click', openDrawer);
    $('history-new')?.addEventListener('click', () => {
        if (state.busy) return;
        drawer.close();
        $('new-search').click();
    });
    $('history-search')?.addEventListener('input', filterHistory);
    function filterHistory() {
        const value = ($('history-search')?.value || '').trim().toLocaleLowerCase('vi');
        const rows = [...document.querySelectorAll('#history-list .gifter-history-row')];
        let visible = 0;
        rows.forEach(row => {
            row.hidden = !row.dataset.title.toLocaleLowerCase('vi').includes(value);
            if (!row.hidden) visible++;
        });
        const empty = $('history-no-match');
        if (empty) empty.hidden = visible > 0 || rows.length === 0;
    }

    async function refreshHistory() {
        const target = $('history-list');
        if (!target) return;
        try {
            $('history-error').hidden = true;
            const items = await app.service.historyList();
            target.replaceChildren();
            if (!items.length) {
                const empty = document.createElement('p');
                empty.textContent = 'Chưa có hội thoại. Bắt đầu tìm quà để lưu gợi ý đầu tiên.';
                target.append(empty);
            }
            for (const chat of items) {
                const row = document.createElement('div');
                row.className = 'gifter-history-row';
                row.dataset.title = chat.title;
                row.classList.toggle('is-current', state.conversationId === chat.id);
                const open = document.createElement('button');
                open.type = 'button';
                open.className = 'history-item';
                open.innerHTML = app.icon('chat');
                const label = document.createElement('span');
                label.className = 'history-item-title';
                label.textContent = chat.title;
                open.title = chat.title;
                if (state.conversationId === chat.id) open.setAttribute('aria-current','true');
                open.append(label);
                open.addEventListener('click', () => openHistory(chat.id));
                const rename = document.createElement('button');
                rename.type = 'button';
                rename.textContent = 'Đổi tên';
                rename.addEventListener('click', async () => {
                    if (state.busy) return;
                    const title = prompt('Tên hội thoại', chat.title);
                    if (title === null || !title.trim()) return;
                    try { await app.service.historyRename(chat.id, title.trim()); await refreshHistory(); }
                    catch (error) { showError('history-error', error); }
                });
                const remove = document.createElement('button');
                remove.type = 'button';
                remove.textContent = 'Xóa';
                remove.addEventListener('click', async () => {
                    if (state.busy || !confirm('Ẩn hội thoại này khỏi lịch sử?')) return;
                    try {
                        await app.service.historyDelete(chat.id);
                        if (state.conversationId === chat.id) $('new-search').click();
                        await refreshHistory();
                    } catch (error) { showError('history-error', error); }
                });
                const actions = document.createElement('div');
                actions.className = 'history-actions';
                actions.append(rename, remove);
                row.append(open, actions);
                target.append(row);
            }
            const unmatched = document.createElement('p');
            unmatched.id = 'history-no-match';
            unmatched.hidden = true;
            unmatched.textContent = 'Không tìm thấy hội thoại phù hợp.';
            target.append(unmatched);
            filterHistory();
        } catch (error) { showError('history-error', error); }
    }

    async function openHistory(id) {
        if (state.busy) return;
        busy(true);
        $('history-error').hidden = true;
        try {
            const turns = await app.service.historyRead(id);
            if (!turns.length) throw new Error('Hội thoại chưa có phản hồi.');
            const last = turns[turns.length - 1].result;
            state.conversationId = id;
            state.profile = last.profile;
            state.products = last.products;
            state.questions = last.questions;
            state.filters = {};
            state.lastMessageId = last.message.id;
            state.pendingFind = null;
            state.pendingRefine = null;
            $('conversation').replaceChildren();
            for (const turn of turns) {
                appendMessages(turn.prompt, turn.result);
                const feedback = $('conversation').lastElementChild.querySelector('.feedback');
                feedback?.querySelectorAll('[data-rating]').forEach(button =>
                    button.setAttribute('aria-pressed', String(button.dataset.rating === turn.rating)));
            }
            document.body.classList.add('has-results');
            $('assistant-mode').textContent = 'Gợi ý với Gemini';
            $('conversation-shell').hidden = false;
            $('conversation-shell').classList.add('is-visible');
            $('results-section').hidden = false;
            $('results-section').classList.add('is-visible');
            $('sort-products').value = 'relevance';
            $('refine-error').hidden = true;
            $('form-error').hidden = true;
            $('gift-form').reset();
            switchTab('describe');
            renderQuestions();
            renderProducts();
            $('gift-prompt').placeholder = 'Kể thêm về họ, hoặc bắt đầu một món quà mới…';
            drawer?.close();
            app.scrollTo($('conversation-shell'));
        } catch (error) { showError('history-error', error); }
        finally { busy(false); }
    }

    if (signedIn) {
        try {
            const raw = sessionStorage.getItem(draftKey);
            sessionStorage.removeItem(draftKey);
            const draft = raw ? JSON.parse(raw) : null;
            if (isCustomer && draft && Date.now() - draft.at < 15 * 60 * 1000) {
                const input = draft.input;
                if (input.mode === 'guide' && input.guide) {
                    switchTab('guide');
                    for (const name of ['recipient','age','occasion','budget']) $(name).value = input.guide[name] || '';
                    $('more-about').value = input.guide.details || '';
                } else {
                    switchTab('describe');
                    $('gift-prompt').value = input.prompt || '';
                }
                app.toast('Đã khôi phục mô tả. Bạn có thể gửi khi sẵn sàng.');
            }
        } catch { /* Không ảnh hưởng ứng dụng nếu nháp không khả dụng. */ }
    }
    if (location.hash === '#chat-history') openDrawer();
    else refreshHistory();
    window.addEventListener('hashchange', () => { if (location.hash === '#chat-history') openDrawer(); });
    refreshBalance();

    // Popup còn lại (Pricing)
    document.querySelectorAll('[data-close-dialog]').forEach(button => button.addEventListener('click', () => button.closest('dialog').close()));
    document.querySelectorAll('dialog').forEach(dialog=>{
        dialog.addEventListener('click', event => {
            if (event.target === dialog) {
                const rect = dialog.getBoundingClientRect();
                if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
            }
        });
    });

})();
