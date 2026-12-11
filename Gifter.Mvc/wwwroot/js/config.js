'use strict';

window.GiftApp.config = Object.freeze({
    requestTimeoutMs: Number(document.getElementById('main-content')?.dataset.requestTimeoutMs) || 125000,
    storagePrefix: 'gifter.v1.'
});
