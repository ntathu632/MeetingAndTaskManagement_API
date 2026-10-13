// Ô Chủ trì và Thư ký: danh sách xổ xuống gồm người tổ chức và những người đã được thêm vào ô Người tham dự.
// Thêm hoặc bớt người tham dự thì danh sách cập nhật; người đang chọn mà bị bớt thì ô tự về mặc định.
(function () {
    var selects = Array.prototype.slice.call(document.querySelectorAll('select[data-role-select]'));
    var source = document.querySelector('.user-picker[data-field="Participants"]');
    if (!selects.length || !source) { return; }

    function build(select) {
        var current = select.value;
        var organizerId = select.dataset.organizerId || '';
        var people = [];
        if (organizerId) { people.push({ id: organizerId, name: (select.dataset.organizerName || 'Người tổ chức') + ' (người tổ chức)' }); }
        ((source._picker && source._picker.getSelected()) || []).forEach(function (p) {
            if (String(p.id) !== organizerId) { people.push({ id: String(p.id), name: p.fullName }); }
        });

        select.replaceChildren();
        if (select.dataset.emptyLabel) {
            var none = document.createElement('option');
            none.value = '';
            none.textContent = select.dataset.emptyLabel;
            select.appendChild(none);
        }
        people.forEach(function (p) {
            var option = document.createElement('option');
            option.value = p.id;
            option.textContent = p.name;
            select.appendChild(option);
        });
        var stillThere = people.some(function (p) { return p.id === current; });
        select.value = stillThere ? current : (select.dataset.emptyLabel ? '' : organizerId);
    }

    source.addEventListener('picker:change', function () { selects.forEach(build); });
    selects.forEach(build);
})();
