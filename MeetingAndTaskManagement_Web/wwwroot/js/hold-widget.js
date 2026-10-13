// Thẻ nổi đếm ngược khi người dùng đang giữ phòng chờ hoàn tất cuộc họp (BR-MTG-22).
// Hỏi máy chủ một lần khi tải trang; việc đếm ngược chạy ở trình duyệt. Không hiện ở chính trang hoàn tất cuộc họp.
(function () {
    var widget = document.getElementById('holdWidget');
    if (!widget) { return; }

    var path = window.location.pathname.toLowerCase();
    if (path.indexOf('/meetings/create') === 0 && /bookingid=/i.test(window.location.search)) { return; }

    var link = widget.querySelector('.hold-widget-link');
    var room = widget.querySelector('.hold-room');
    var time = widget.querySelector('.hold-time');
    var cta = widget.querySelector('.hold-cta');
    var close = widget.querySelector('.hold-widget-close');
    var end = 0;
    var timer = null;

    function pad(n) { return (n < 10 ? '0' : '') + n; }

    function tick() {
        var left = Math.max(0, Math.floor((end - Date.now()) / 1000));
        time.textContent = pad(Math.floor(left / 60)) + ':' + pad(left % 60);
        widget.classList.toggle('hold-widget--warn', left <= 300 && left > 120);
        widget.classList.toggle('hold-widget--danger', left <= 120);
        if (left === 0) {
            clearInterval(timer);
            time.textContent = 'Hết giờ';
            cta.textContent = 'Phòng đã được nhả. Hãy đặt lại phòng.';
            link.removeAttribute('href');
            setTimeout(function () { widget.classList.add('d-none'); }, 5000);
        }
    }

    close.addEventListener('click', function () { widget.classList.add('d-none'); clearInterval(timer); });

    fetch('/ajax/my-hold', { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
        .then(function (r) { return r.ok ? r.json() : null; })
        .then(function (hold) {
            if (!hold || !hold.expiresAt) { return; }
            end = new Date(hold.expiresAt).getTime();
            if (isNaN(end) || end <= Date.now()) { return; }
            room.textContent = hold.roomName || 'Phòng họp';
            link.href = hold.url;
            widget.classList.remove('d-none');
            timer = setInterval(tick, 1000);
            tick();
        })
        .catch(function () { });
})();
