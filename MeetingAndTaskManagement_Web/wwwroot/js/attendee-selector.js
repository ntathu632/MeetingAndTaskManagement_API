// Bảng "Chọn theo phòng ban" ở form tạo cuộc họp: chọn phòng ban, thấy thành viên, ai đang bận ở khung giờ họp thì bị khóa (BR-MTG-04a),
// tích chọn rồi thêm vào ô Người tham dự (.user-picker[data-field="Participants"]).
(function () {
    var panel = document.querySelector('[data-attendee-panel]');
    if (!panel) { return; }

    var targetField = panel.dataset.targetField || 'Participants';
    var timeNames = (panel.dataset.timeInputs || '').split(',');
    var excludeId = panel.dataset.excludeId || '';
    var select = panel.querySelector('[data-attendee-dept]');
    var filter = panel.querySelector('[data-attendee-filter]');
    var list = panel.querySelector('[data-attendee-list]');
    var hint = panel.querySelector('[data-attendee-hint]');
    var addButton = panel.querySelector('[data-attendee-add]');
    var allButton = panel.querySelector('[data-attendee-all]');
    var counter = panel.querySelector('[data-attendee-count]');
    var members = [];
    var organizerId = panel.dataset.organizerId || '';
    var organizerNotice = document.querySelector('[data-organizer-busy]');

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) { node.className = className; }
        if (text !== undefined) { node.textContent = text; }
        return node;
    }
    function get(url) {
        return fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : []; })
            .catch(function () { return []; });
    }
    function toUtc(value) {
        if (!value) { return null; }
        var d = new Date(value + (value.length === 16 ? ':00' : '') + '+07:00');
        return isNaN(d.getTime()) ? null : d.toISOString();
    }
    function inputByName(name) { return name ? document.querySelector('[name="' + name + '"]') : null; }
    function timeWindow() {
        var a = inputByName(timeNames[0]), b = inputByName(timeNames[1]);
        var s = toUtc(a && a.value), e = toUtc(b && b.value);
        return s && e && e > s ? { start: s, end: e } : null;
    }
    function picker() { return document.querySelector('.user-picker[data-field="' + targetField + '"]'); }
    function alreadyAdded(id) {
        var p = picker();
        return !!(p && p._picker && p._picker.getSelected().some(function (s) { return s.id === id; }));
    }

    function selectable(member) { return !alreadyAdded(member.id); }
    function checkedBoxes() { return Array.prototype.slice.call(list.querySelectorAll('input[type=checkbox]:checked')); }

    function updateCount() {
        var n = checkedBoxes().length;
        counter.textContent = String(n);
        addButton.disabled = n === 0;
    }

    function render() {
        list.replaceChildren();
        var keyword = filter.value.trim().toLowerCase();
        var shown = members.filter(function (m) { return !keyword || m.fullName.toLowerCase().indexOf(keyword) >= 0; });
        if (!select.value) { hint.textContent = 'Chọn một phòng ban để xem nhân viên.'; allButton.disabled = true; updateCount(); return; }
        if (shown.length === 0) {
            list.appendChild(el('div', 'list-group-item small text-muted', members.length ? 'Không có ai khớp bộ lọc' : 'Phòng ban chưa có thành viên đang hoạt động'));
        }
        var busyCount = 0;
        shown.forEach(function (m) {
            var row = el('label', 'list-group-item d-flex align-items-start gap-2 py-2');
            var box = el('input', 'form-check-input mt-1');
            box.type = 'checkbox';
            box.value = String(m.id);
            var added = alreadyAdded(m.id);
            box.disabled = added;
            box.addEventListener('change', updateCount);
            var text = el('div', 'flex-grow-1 min-w-0');
            text.appendChild(el('div', m.busy ? 'text-muted' : null, m.fullName));
            if (m.detail) { text.appendChild(el('div', 'small text-muted', m.detail)); }
            if (m.busy) { busyCount++; text.appendChild(el('div', 'small text-danger', m.busy.text)); }
            else if (added) { text.appendChild(el('div', 'small text-success', 'Đã có trong danh sách người tham dự')); }
            row.append(box, text);
            list.appendChild(row);
        });
        hint.textContent = timeWindow()
            ? (busyCount ? busyCount + ' người có lịch trùng giờ. Bạn vẫn có thể gửi lời mời; họ cần xác nhận hoặc từ chối.' : 'Tất cả đều rảnh ở khung giờ này.')
            : 'Nhập thời gian bắt đầu và kết thúc để biết ai đang bận.';
        allButton.disabled = shown.every(function (m) { return !selectable(m); });
        updateCount();
    }

    function load() {
        if (!select.value) { members = []; render(); return; }
        var w = timeWindow();
        var url = '/ajax/departments/' + select.value + '/members' + (w ? '?start=' + encodeURIComponent(w.start) + '&end=' + encodeURIComponent(w.end) + (excludeId ? '&excludeId=' + excludeId : '') : '');
        list.replaceChildren(el('div', 'list-group-item small text-muted', 'Đang tải...'));
        get(url).then(function (items) { members = items; render(); });
    }

    // Người tổ chức cũng là người tham dự nên cũng không được bận ở khung giờ này (BR-MTG-04a)
    function checkOrganizer() {
        var w = timeWindow();
        if (!organizerId || !organizerNotice) { return; }
        if (!w) { organizerNotice.classList.add('d-none'); return; }
        get('/ajax/users/busy?ids=' + organizerId + '&start=' + encodeURIComponent(w.start) + '&end=' + encodeURIComponent(w.end) + (excludeId ? '&excludeId=' + excludeId : ''))
            .then(function (map) {
                var text = Array.isArray(map) ? null : map[organizerId];
                organizerNotice.textContent = text ? 'Bạn đang bận ở cuộc họp khác trong khung giờ này. ' + text + '. Hãy đổi thời gian họp.' : '';
                organizerNotice.classList.toggle('d-none', !text);
            });
    }

    // Danh sách phòng ban
    get('/ajax/departments').then(function (items) {
        items.forEach(function (d) {
            var option = el('option', null, d.fullName);
            option.value = String(d.id);
            select.appendChild(option);
        });
    });

    var modalHost = panel.closest('.modal');
    if (modalHost) { modalHost.addEventListener('show.bs.modal', load); }
    select.addEventListener('change', load);
    filter.addEventListener('input', render);
    timeNames.forEach(function (name) {
        var field = inputByName(name);
        if (field) { field.addEventListener('change', load); field.addEventListener('change', checkOrganizer); }
    });

    allButton.addEventListener('click', function () {
        list.querySelectorAll('input[type=checkbox]').forEach(function (box) { if (!box.disabled) { box.checked = true; } });
        updateCount();
    });

    addButton.addEventListener('click', function () {
        var ids = checkedBoxes().map(function (b) { return parseInt(b.value, 10); });
        var chosen = members.filter(function (m) { return ids.indexOf(m.id) >= 0 && selectable(m); })
            .map(function (m) { return { id: m.id, fullName: m.fullName, detail: m.detail }; });
        var p = picker();
        if (p && chosen.length) { p.dispatchEvent(new CustomEvent('picker:add', { detail: { items: chosen } })); }
        render();
        // Chọn xong thì đóng cửa sổ; người vừa thêm đã nằm trong bảng Người tham dự
        var modalEl = panel.closest('.modal');
        if (modalEl && window.bootstrap) { var modal = window.bootstrap.Modal.getInstance(modalEl); if (modal) { modal.hide(); } }
    });

    // Danh sách người tham dự đổi thì vẽ lại để cập nhật "Đã có trong danh sách"
    document.addEventListener('picker:change', function (event) {
        if (event.target && event.target.dataset && event.target.dataset.field === targetField) { render(); }
    });

    render();
    checkOrganizer();
})();
