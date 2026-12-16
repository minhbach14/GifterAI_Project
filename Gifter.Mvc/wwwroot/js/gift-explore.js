(function () {
    'use strict';
    const form = document.getElementById('explore-form');
    const submit = document.getElementById('explore-submit');
    const status = document.getElementById('explore-status');

    function setLoading(loading) {
        submit.disabled = loading;
        submit.classList.toggle('is-loading', loading);
        status.hidden = !loading;
    }

    // Bỏ các ô trống để đường dẫn gọn và dễ chia sẻ.
    form.addEventListener('formdata', event => {
        for (const [name, value] of [...event.formData]) {
            if (!String(value).trim()) event.formData.delete(name);
        }
    });
    form.addEventListener('submit', () => setLoading(true));
    document.querySelectorAll('[data-explore-search]').forEach(link =>
        link.addEventListener('click', event => {
            if (!event.ctrlKey && !event.metaKey && !event.shiftKey) setLoading(true);
        }));

    // Quay lại bằng nút Back có thể khôi phục trang đang ở trạng thái chờ.
    addEventListener('pageshow', () => setLoading(false));
})();
