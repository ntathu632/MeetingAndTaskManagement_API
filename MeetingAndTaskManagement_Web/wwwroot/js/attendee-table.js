// Bảng "Người tham dự" ở cột phải form tạo cuộc họp: người tổ chức ở dòng đầu, tiếp theo những người đã thêm,
// cột Vai trò theo ô Chủ trì / Thư ký, nút × bỏ người ra khỏi danh sách. Dữ liệu lấy từ ô chọn người (.user-picker[data-field="Participants"]).
(function () {
    var box = document.querySelector('[data-attendee-table]');
    var source = document.querySelector('.user-picker[data-field="Participants"]');
    if (!box || !source) { return; }

    var body = box.querySelector('[data-attendee-table-body]');
    var count = box.querySelector('[data-attendee-table-count]');
    var empty = box.querySelector('[data-attendee-table-empty]');
    var organizerId = box.dataset.organizerId || '';
    var organizerName = box.dataset.organizerName || 'Người tổ chức';
    var chair = document.getElementById('ChairId');
    var secretary = document.getElementById('SecretaryId');

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) { node.className = className; }
        if (text !== undefined) { node.textContent = text; }
        return node;
    }
    function rolesOf(id) {
        var roles = [];
        if (String(id) === organizerId) { roles.push('Người tổ chức'); }
        if (chair && chair.value === String(id)) { roles.push('Chủ trì'); }
        if (secretary && secretary.value === String(id)) { roles.push('Thư ký'); }
        return roles;
    }

    function row(index, person, removable) {
        var tr = el('tr');
        tr.appendChild(el('td', 'text-center text-muted', String(index)));
        var name = el('td');
        name.appendChild(el('div', null, person.fullName));
        if (person.detail) { name.appendChild(el('div', 'small text-muted', person.detail)); }
        if (person.busy) { name.appendChild(el('div', 'small text-danger', person.busy)); }
        tr.appendChild(name);
        var role = el('td');
        rolesOf(person.id).forEach(function (r) { role.appendChild(el('span', 'badge bg-light text-dark border me-1', r)); });
        tr.appendChild(role);
        var action = el('td', 'text-end');
        if (removable) {
            var remove = el('button', 'btn btn-outline-secondary btn-sm');
            remove.type = 'button';
            remove.setAttribute('aria-label', 'Bỏ ' + person.fullName);
            var icon = el('i', 'fas fa-times');
            icon.setAttribute('aria-hidden', 'true');
            remove.appendChild(icon);
            remove.addEventListener('click', function () { source._picker.remove(person.id); });
            action.appendChild(remove);
        }
        tr.appendChild(action);
        return tr;
    }

    function render() {
        body.replaceChildren();
        var people = ((source._picker && source._picker.getSelected()) || []).filter(function (p) { return String(p.id) !== organizerId; });
        var index = 1;
        if (organizerId) { body.appendChild(row(index++, { id: organizerId, fullName: organizerName }, false)); }
        people.forEach(function (p) { body.appendChild(row(index++, p, true)); });
        count.textContent = String(index - 1);
        empty.classList.toggle('d-none', people.length > 0);
    }

    source.addEventListener('picker:render', render);
    source.addEventListener('picker:change', render);
    [chair, secretary].forEach(function (select) { if (select) { select.addEventListener('change', render); } });
    render();
})();
