// Lịch phòng của ngày đã chọn trên form đặt phòng: thanh thời gian 06:00 đến 22:00, khung đã có người đặt tô đỏ,
// khung đang chọn viền xanh; báo ngay nếu khung đang chọn trùng với lịch đã đặt.
(function () {
    var box = document.querySelector('[data-room-day]');
    if (!box) { return; }
    var roomId = box.dataset.roomId;
    var form = box.closest('form');
    if (!roomId || !form) { return; }

    var startInput = form.querySelector('[name="StartLocal"]');
    var endInput = form.querySelector('[name="EndLocal"]');
    var bar = box.querySelector('[data-room-day-bar]');
    var list = box.querySelector('[data-room-day-list]');
    var overlap = box.querySelector('[data-room-day-overlap]');
    var dateLabel = box.querySelector('[data-room-day-date]');
    if (!startInput || !endInput || !bar) { return; }

    var FROM = 6 * 60, TO = 22 * 60;
    var items = [];
    var loadedDate = null;

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) { node.className = className; }
        if (text !== undefined) { node.textContent = text; }
        return node;
    }
    function dateOf(value) { return value && value.length >= 10 ? value.slice(0, 10) : null; }
    function minutes(value) {
        return value && value.length >= 16 ? parseInt(value.slice(11, 13), 10) * 60 + parseInt(value.slice(14, 16), 10) : null;
    }
    function percent(minute) { return Math.max(0, Math.min(100, (minute - FROM) * 100 / (TO - FROM))); }
    function segment(className, from, to, title) {
        var node = el('div', className);
        var left = percent(from), right = percent(to);
        node.style.left = left + '%';
        node.style.width = Math.max(right - left, 0.8) + '%';
        if (title) { node.title = title; }
        return node;
    }

    function render() {
        bar.replaceChildren();
        items.forEach(function (item) {
            if (item.endMin > FROM && item.startMin < TO) {
                bar.appendChild(segment('room-day-busy', item.startMin, item.endMin, item.from + ' – ' + item.to + ' · ' + item.label));
            }
        });

        var selStart = minutes(startInput.value), selEnd = minutes(endInput.value);
        var sameDay = dateOf(startInput.value) === dateOf(endInput.value);
        if (selStart !== null && selEnd !== null && sameDay && selEnd > selStart) {
            bar.appendChild(segment('room-day-selected', selStart, selEnd, 'Khung giờ bạn chọn'));
        }

        list.replaceChildren();
        if (items.length === 0) {
            list.appendChild(el('span', 'text-success', 'Chưa có lượt đặt nào trong ngày này.'));
        } else {
            list.appendChild(el('span', 'text-muted', 'Đã đặt: '));
            list.appendChild(document.createTextNode(items.map(function (i) { return i.from + '–' + i.to; }).join(' · ')));
        }

        var conflict = null;
        if (selStart !== null && selEnd !== null && sameDay) {
            conflict = items.find(function (i) { return selStart < i.endMin && i.startMin < selEnd; }) || null;
        }
        overlap.classList.toggle('d-none', !conflict);
        overlap.textContent = conflict ? 'Khung giờ bạn chọn trùng với lượt đã đặt ' + conflict.from + ' – ' + conflict.to + '. Hãy chọn giờ khác.' : '';
    }

    function load() {
        var date = dateOf(startInput.value);
        if (!date) { items = []; loadedDate = null; render(); return; }
        if (date === loadedDate) { render(); return; }
        loadedDate = date;
        fetch('/ajax/rooms/' + roomId + '/day?date=' + encodeURIComponent(date), { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : { items: [] }; })
            .then(function (data) {
                items = data.items || [];
                if (dateLabel) { dateLabel.textContent = data.date || date; }
                render();
            })
            .catch(function () { items = []; render(); });
    }

    [startInput, endInput].forEach(function (input) {
        input.addEventListener('change', load);
        input.addEventListener('input', load);
    });
    load();
})();
