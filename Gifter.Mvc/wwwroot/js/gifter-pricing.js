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
(() => {
    const forms = document.querySelectorAll(".js-add-to-cart");
    const toast = document.getElementById("cart-toast");

    if (!forms.length || !toast) return;

    const title = document.getElementById("cart-toast-title");
    const message = document.getElementById("cart-toast-message");
    const closeButton = toast.querySelector(".cart-toast-close");

    let toastTimer;
    let isProcessing = false;

    function hideToast() {
        clearTimeout(toastTimer);
        toast.hidden = true;
    }

    function showToast(text, success = true) {
        clearTimeout(toastTimer);
        title.textContent = success ? "Đã thêm vào giỏ hàng" : "Không thể thêm vào giỏ";
        toast.classList.toggle("is-error", !success);
        toast.querySelector(".cart-toast-icon").textContent = success ? "✓" : "!";

        toast.hidden = false;
        message.textContent = text;

        toastTimer = setTimeout(hideToast, 5000);
    }

    function updateCartCount(count) {
        document.querySelectorAll(".cart-nav-count").forEach(element => { element.textContent = count; });
        document.querySelectorAll(".cart-nav-link").forEach(element => { element.setAttribute("aria-label", `Giỏ hàng có ${count} gói AI`);});}
    closeButton.addEventListener("click", hideToast);

    forms.forEach(form => {
        form.addEventListener("submit", async event => {
            event.preventDefault();

            if (isProcessing) return;

            isProcessing = true;

            const button = form.querySelector('button[type="submit"]');

            const originalText = button.textContent;
            const formData = new FormData(form);

            // Tránh gửi nhiều yêu cầu cập nhật Session đồng thời.
            forms.forEach(item => {item.querySelector('button[type="submit"]').disabled = true;});
            button.textContent = "Đang thêm...";

            try {
                const response = await fetch(form.action, {
                    method: "POST",
                    credentials: "same-origin",
                    headers: {"X-Requested-With": "XMLHttpRequest"},
                    body: formData
                });

                if (response.redirected ||
                    response.status === 401 ||
                    response.status === 403) {
                    showToast("Vui lòng tải lại trang và đăng nhập nếu cần.",false);
                    return;
                }

                const contentType = response.headers.get("content-type") || "";

                if (!contentType.includes("application/json")) {
                    throw new Error("Invalid response");
                }

                const result = await response.json();

                if (!response.ok || !result.success) {
                    showToast(result.message || "Không thể thêm gói AI.", false);
                    return;
                }

                updateCartCount(result.cartCount);

                showToast(result.message);

            } catch (error) {
                showToast("Chưa xác nhận được kết quả. Vui lòng kiểm tra giỏ hàng.", false);
            } finally {
                isProcessing = false;
                forms.forEach(item => {item.querySelector('button[type="submit"]').disabled = false;});
                button.textContent = originalText;
            }
        });
    });
})();
