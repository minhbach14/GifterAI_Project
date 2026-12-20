(() => {
    'use strict';
    const page = document.getElementById('profile-page');
    const editor = document.getElementById('profile-editor');
    const form = document.getElementById('profile-edit-form');
    if (!page || !editor || !form) return;
    const open = document.getElementById('open-profile-editor');
    const cancel = document.getElementById('cancel-profile-editor');
    const photo = document.getElementById('profile-photo');
    const photoError = document.getElementById('profile-photo-error');
    const remove = document.getElementById('remove-profile-avatar');
    const name = document.getElementById('profile-full-name');
    const avatar = document.getElementById('avatar-preview');
    const image = document.getElementById('avatar-preview-image');
    const initials = document.getElementById('avatar-preview-initials');
    const bio = document.getElementById('profile-bio');
    const counter = document.getElementById('bio-counter');
    const initialSrc = image.getAttribute('src');
    let objectUrl = null;

    function getInitials(value) {
        const words = value.trim().split(/\s+/).filter(Boolean);
        if (!words.length) return 'U';
        return (words.length === 1 ? words[0].slice(0, 2) :
            words[0][0] + words[words.length - 1][0]).toUpperCase();
    }
    function render() {
        const theme = form.querySelector('input[name="Edit.AvatarTheme"]:checked')?.value || 'violet';
        avatar.className = 'profile-avatar avatar-theme-' + theme;
        initials.textContent = getInitials(name.value);
        if (objectUrl) URL.revokeObjectURL(objectUrl);
        objectUrl = photo.files[0] ? URL.createObjectURL(photo.files[0]) : null;
        const src = objectUrl || (!remove.checked ? initialSrc : null);
        if (src) image.src = src;
        else image.removeAttribute('src');
        image.hidden = !src;
        initials.hidden = !!src;
        counter.textContent = bio.value.length + '/250';
    }
    function closeEditor() {
        form.reset();
        photoError.textContent = '';
        render();
        editor.close();
        if (page.dataset.openEditor === 'true') {
            // GET sau khi hủy, bỏ ModelState lỗi và dữ liệu form chưa lưu.
            location.assign(page.dataset.profileUrl);
        }
    }
    open.addEventListener('click', event => {
        event.preventDefault();
        render();
        if (!editor.open) editor.showModal();
    });
    cancel.addEventListener('click', closeEditor);
    editor.addEventListener('cancel', event => {
        event.preventDefault();
        closeEditor();
    });
    photo.addEventListener('change', () => {
        photoError.textContent = '';
        const file = photo.files[0];
        if (file && (!['image/jpeg', 'image/png'].includes(file.type) || file.size > 1024 * 1024 || file.size === 0)) {
            photoError.textContent = 'Chọn ảnh JPEG/PNG có dung lượng tối đa 1 MB.';
            photo.value = '';
        } else if (file) {
            remove.checked = false;
        }
        render();
    });
    remove.addEventListener('change', () => {
        if (remove.checked) photo.value = '';
        render();
    });
    name.addEventListener('input', render);
    bio.addEventListener('input', () => counter.textContent = bio.value.length + '/250');
    form.querySelectorAll('input[name="Edit.AvatarTheme"]').forEach(el => el.addEventListener('change', render));
    window.addEventListener('pagehide', () => { if (objectUrl) URL.revokeObjectURL(objectUrl); });
    if (page.dataset.openEditor === 'true') {
        render();
        editor.showModal();
    }
})();
