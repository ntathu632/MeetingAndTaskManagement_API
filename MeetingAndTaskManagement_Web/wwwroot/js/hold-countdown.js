// Đồng hồ đếm ngược thời gian giữ phòng khi hoàn tất cuộc họp từ lượt giữ phòng (BR-MTG-22).
// Hết giờ thì báo phòng đã được nhả và đưa về trang đặt phòng.
(function () {
    var box = document.querySelector('[data-hold-expires]');
    if (!box || !box.dataset.holdExpires) { return; }
    var end = new Date(box.dataset.holdExpires).getTime();
    var out = box.querySelector('[data-hold-countdown]');
    var text = box.querySelector('.hold-text');
    if (isNaN(end) || !out) { return; }
    var timer = null;

    function pad(n) { return (n < 10 ? '0' : '') + n; }

    function tick() {
        var left = Math.max(0, Math.floor((end - Date.now()) / 1000));
        out.textContent = pad(Math.floor(left / 60)) + ':' + pad(left % 60);
        if (left === 0) {
            clearInterval(timer);
            box.classList.remove('alert-info');
            box.classList.add('alert-danger');
            if (text) { text.textContent = 'Đã hết thời gian giữ phòng, phòng đã được nhả. Đang quay lại trang đặt phòng...'; }
            setTimeout(function () { window.location.href = box.dataset.holdRedirect || '/Rooms'; }, 3000);
        }
    }

    timer = setInterval(tick, 1000);
    tick();
})();
