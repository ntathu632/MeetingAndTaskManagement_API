// Thẻ nhắc nổi cho mọi người tham dự (đã nhận lời, chưa trả lời; người từ chối thì không có): cuộc họp sắp tới giờ (trước 15 phút) mà chưa ai bắt đầu (BR-MTG-23).
// Người tổ chức, chủ trì, thư ký thấy nút "Mở cuộc họp" để bắt đầu. Hỏi máy chủ một lần khi tải trang, đếm ngược ở trình duyệt.
// Quá 15 phút sau giờ họp mà chưa ai bắt đầu thì cuộc họp tự bị hủy.
(function () {
    var widget = document.getElementById('startWidget');
    if (!widget) { return; }

    var link = widget.querySelector('.start-widget-link');
    var label = widget.querySelector('.start-label');
    var title = widget.querySelector('.start-title');
    var room = widget.querySelector('.start-room');
    var time = widget.querySelector('.start-time');
    var cta = widget.querySelector('.start-cta');
    var close = widget.querySelector('.start-widget-close');
    var startAt = 0, cancelAt = 0, canStart = false, timer = null;

    function pad(n) { return (n < 10 ? '0' : '') + n; }
    function mmss(ms) { var s = Math.max(0, Math.floor(ms / 1000)); return pad(Math.floor(s / 60)) + ':' + pad(s % 60); }

    function tick() {
        var now = Date.now();
        if (now < startAt) {
            label.textContent = 'Sắp tới giờ họp';
            time.textContent = 'Còn ' + mmss(startAt - now);
            widget.classList.remove('start-widget--late');
        } else if (now < cancelAt) {
            label.textContent = canStart ? 'Đã tới giờ họp, chưa ai bắt đầu' : 'Đã tới giờ họp, chờ chủ trì mở họp';
            time.textContent = canStart ? 'Tự hủy sau ' + mmss(cancelAt - now) : 'Sắp bắt đầu';
            widget.classList.add('start-widget--late');
        } else {
            clearInterval(timer);
            label.textContent = 'Cuộc họp đã bị hủy';
            time.textContent = 'Người chủ trì vắng mặt';
            cta.textContent = '';
            link.removeAttribute('href');
            setTimeout(function () { widget.classList.add('d-none'); }, 6000);
        }
    }

    close.addEventListener('click', function () { widget.classList.add('d-none'); clearInterval(timer); });

    fetch('/ajax/my-start', { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
        .then(function (r) { return r.ok ? r.json() : null; })
        .then(function (item) {
            if (!item || !item.startAt) { return; }
            // Đang ở chính trang cuộc họp đó thì không cần nhắc
            if (window.location.pathname.toLowerCase() === '/meetings/details/' + item.id) { return; }
            startAt = new Date(item.startAt).getTime();
            cancelAt = new Date(item.cancelAt).getTime();
            canStart = !!item.canStart;
            cta.textContent = canStart ? 'Bấm để mở cuộc họp →' : 'Bấm để xem cuộc họp →';
            if (isNaN(startAt) || isNaN(cancelAt) || cancelAt <= Date.now()) { return; }
            title.textContent = item.title;
            room.textContent = (item.roomName ? item.roomName + ' · ' : '') + 'Bắt đầu lúc ' + item.startLabel;
            link.href = item.url;
            widget.classList.remove('d-none');
            timer = setInterval(tick, 1000);
            tick();
        })
        .catch(function () { });
})();
