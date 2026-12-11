(function () {
    'use strict';
    const app = window.GiftApp;
    const cardTemplate = document.getElementById('product-card-template');
    const offerTemplate = document.getElementById('product-offer-template');

    function offersFor(product) {
        if (Array.isArray(product.offers) && product.offers.length) {
            return product.offers.filter(offer => offer && app.safeURL(offer.url) && Number.isFinite(offer.price) && offer.price > 0);
        }
        // Tương thích dữ liệu hội thoại cũ được lưu trong SQLite.
        if (product.linkType === 'product') return [{ platform: product.merchant, name: product.name, price: product.price, url: product.purchaseUrl }];
        return [];
    }

    function makeOffer(offer) {
        const link = offerTemplate.content.firstElementChild.cloneNode(true);
        link.href = app.safeURL(offer.url);
        link.querySelector('[data-offer-platform]').textContent = offer.platform;
        link.querySelector('[data-offer-name]').textContent = offer.name;
        link.querySelector('[data-offer-price]').textContent = app.money(offer.price);
        link.setAttribute('aria-label', `Xem ${offer.name} tại ${offer.platform}, ${app.money(offer.price)}, mở tab mới`);
        return link;
    }

    function render(product, { featured, saved, imageHtml }) {
        const card = cardTemplate.content.firstElementChild.cloneNode(true);
        const find = selector => card.querySelector(selector);
        const imageSlot = find('[data-card-image]');
        // imageHtml được tạo bởi productImage() đã escape dữ liệu và kiểm tra HTTPS.
        imageSlot.outerHTML = imageHtml;
        find('[data-card-badge]').hidden = !featured;
        const save = find('[data-save]');
        save.dataset.save = product.id;
        save.setAttribute('aria-label', `${saved ? 'Bỏ lưu' : 'Lưu'} ${product.ideaName || product.name}`);
        save.setAttribute('aria-pressed', String(saved));
        const offers = offersFor(product);
        find('[data-card-category]').textContent = `${product.category || 'Quà tặng'} · ${offers.length ? `${offers.length} nơi bán` : 'Ý tưởng Gemini'}`;
        find('[data-card-title]').textContent = product.ideaName || product.name;
        find('[data-card-reason]').textContent = product.reason || product.description;
        for (const keyword of product.keywords.slice(0, 3)) {
            const tag = document.createElement('span'); tag.textContent = keyword; find('[data-card-tags]').append(tag);
        }
        const price = find('[data-card-price]');
        price.textContent = product.price == null ? 'Chưa có giá' : app.money(product.price);
        if (product.price != null) {
            const note = document.createElement('small'); note.textContent = offers.length ? ' giá gợi ý chính' : ' AI ước tính'; price.append(note);
        }
        const list = find('[data-card-offers]');
        if (offers.length) {
            for (const offer of offers) list.append(makeOffer(offer));
        } else {
            const link = document.createElement('a'); link.className = 'merchant-link'; link.href = app.safeURL(product.purchaseUrl);
            link.target = '_blank'; link.rel = 'noopener noreferrer'; link.textContent = `Tìm trên ${product.merchant}`; list.append(link);
        }
        return card;
    }
    app.productCard = { render, offersFor };
})();
