// Các trang đăng nhập: nút hiện / ẩn mật khẩu
(function () {
    document.querySelectorAll('[data-toggle-password]').forEach(function (button) {
        var input = button.closest('.ms-field').querySelector('input');
        var eyeOn = button.querySelector('.ms-eye-on');
        var eyeOff = button.querySelector('.ms-eye-off');

        button.addEventListener('click', function () {
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            button.setAttribute('aria-pressed', show ? 'true' : 'false');
            button.setAttribute('aria-label', show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
            eyeOn.classList.toggle('d-none', show);
            eyeOff.classList.toggle('d-none', !show);
        });
    });
})();
