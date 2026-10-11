// Form tạo / sửa cuộc họp (SCR-08)
(function () {
    var form = document.getElementById('meetingForm');
    if (!form) {
        return;
    }

    // Hiện / ẩn phòng họp và link theo hình thức (BR-MTG-03)
    var type = document.getElementById('meetingType');
    function syncType() {
        form.querySelectorAll('[data-visible-for]').forEach(function (block) {
            var visible = block.dataset.visibleFor.split(',').indexOf(type.value) >= 0;
            block.classList.toggle('d-none', !visible);
        });
    }
    type.addEventListener('change', syncType);
    syncType();

    // "Vẫn gửi / Vẫn lưu" sau cảnh báo mềm (BR-MTG-04): gửi lại chính form này với ignoreWarnings = true
    form.querySelectorAll('[data-confirm-warnings]').forEach(function (button) {
        button.addEventListener('click', function () {
            form.elements['IgnoreWarnings'].value = 'true';
            if (button.dataset.confirmWarnings === 'send') {
                var action = document.createElement('input');
                action.type = 'hidden';
                action.name = 'SubmitAction';
                action.value = 'send';
                form.appendChild(action);
            }
            form.submit();
        });
    });

    // Chọn phòng trống gợi ý
    form.querySelectorAll('[data-pick-room]').forEach(function (button) {
        button.addEventListener('click', function () {
            var room = document.getElementById('meetingRoom');
            room.value = button.dataset.pickRoom;
            room.focus();
        });
    });

    // FR-MTG-05: kiểm tra trước khi lưu
    var checkButton = document.getElementById('checkMeeting');
    var checkResult = document.getElementById('checkResult');

    function line(className, text) {
        var node = document.createElement('div');
        node.className = className;
        node.textContent = text;
        return node;
    }

    function showCheck(data) {
        checkResult.replaceChildren();
        if (data.roomConflict) {
            var dates = data.conflictDates && data.conflictDates.length > 0 ? ' Các ngày trùng: ' + data.conflictDates.join(', ') + '.' : '';
            checkResult.appendChild(line('alert alert-danger py-2 mb-2', 'Phòng đã có cuộc họp khác trong khoảng thời gian này.' + dates));
        }
        if (data.suggestedRooms && data.suggestedRooms.length > 0) {
            var wrap = document.createElement('div');
            wrap.className = 'mb-2 d-flex flex-wrap gap-2 align-items-center';
            wrap.appendChild(line('small text-muted', 'Phòng trống:'));
            data.suggestedRooms.forEach(function (room) {
                var button = document.createElement('button');
                button.type = 'button';
                button.className = 'btn btn-outline-primary btn-sm';
                button.textContent = room.name + ' (' + room.capacity + ' chỗ)';
                button.addEventListener('click', function () {
                    document.getElementById('meetingRoom').value = room.id;
                });
                wrap.appendChild(button);
            });
            checkResult.appendChild(wrap);
        }
        if (data.warnings && data.warnings.length > 0) {
            var list = document.createElement('ul');
            list.className = 'alert alert-warning py-2 ps-4 mb-0';
            data.warnings.forEach(function (text) {
                var item = document.createElement('li');
                item.textContent = text;
                list.appendChild(item);
            });
            checkResult.appendChild(list);
        }
        if (!data.roomConflict && (!data.warnings || data.warnings.length === 0)) {
            checkResult.appendChild(line('alert alert-success py-2 mb-0', 'Phòng còn trống và mọi người tham dự đều rảnh.'));
        }
    }

    if (checkButton) {
        checkButton.addEventListener('click', function () {
            checkResult.replaceChildren(line('small text-muted', 'Đang kiểm tra...'));
            fetch(checkButton.dataset.checkUrl, { method: 'POST', body: new FormData(form), credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
                .then(function (response) {
                    return response.json().then(function (data) { return { ok: response.ok, data: data }; });
                })
                .then(function (result) {
                    if (result.ok) { showCheck(result.data); }
                    else { checkResult.replaceChildren(line('alert alert-danger py-2 mb-0', result.data.message || 'Không kiểm tra được.')); }
                })
                .catch(function () {
                    checkResult.replaceChildren(line('alert alert-danger py-2 mb-0', 'Không kiểm tra được, vui lòng thử lại.'));
                });
        });
    }

    // FR-MTG-17: lịch rảnh/bận trong ngày bắt đầu của những người đã chọn (chủ trì, thư ký, người tham dự); không hiện tiêu đề cuộc họp
    var availabilityButton = document.getElementById('showAvailability');
    var availabilityResult = document.getElementById('availabilityResult');
    if (availabilityButton) {
        availabilityButton.addEventListener('click', function () {
            var people = {};
            function add(id, name) { if (id) { people[id] = name || ('Người dùng #' + id); } }
            form.querySelectorAll('[name$=".UserId"]').forEach(function (input) {
                var prefix = input.name.slice(0, -'UserId'.length);
                var nameInput = form.elements[prefix + 'FullName'];
                add(input.value, nameInput ? nameInput.value : null);
            });
            add((form.elements['ChairId'] || {}).value, (form.elements['ChairName'] || {}).value);
            add((form.elements['SecretaryId'] || {}).value, (form.elements['SecretaryName'] || {}).value);

            var ids = Object.keys(people);
            var start = form.elements['StartLocal'].value;
            if (ids.length === 0) {
                availabilityResult.replaceChildren(line('small text-muted', 'Chọn chủ trì, thư ký hoặc người tham dự để xem lịch.'));
                return;
            }
            if (!start) {
                availabilityResult.replaceChildren(line('small text-muted', 'Vui lòng nhập thời gian bắt đầu để biết ngày cần xem.'));
                return;
            }

            availabilityResult.replaceChildren(line('small text-muted', 'Đang tải lịch...'));
            var url = availabilityButton.dataset.availabilityUrl + '?userIds=' + ids.slice(0, 20).join(',') + '&date=' + start.slice(0, 10);
            fetch(url, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
                .then(function (response) {
                    return response.json().then(function (data) { return { ok: response.ok, data: data }; });
                })
                .then(function (result) {
                    if (!result.ok) {
                        availabilityResult.replaceChildren(line('alert alert-danger py-2 mb-0', result.data.message || 'Không tải được lịch.'));
                        return;
                    }
                    var table = document.createElement('div');
                    table.className = 'list-group';
                    result.data.forEach(function (user) {
                        var row = document.createElement('div');
                        row.className = 'list-group-item d-flex flex-column flex-sm-row gap-1 justify-content-between';
                        row.appendChild(line('fw-semibold', people[user.userId]));
                        var text = user.slots.length === 0
                            ? 'Rảnh cả ngày'
                            : user.slots.map(function (slot) { return slot.start + '–' + slot.end + (slot.tentative ? ' (chưa chắc)' : ' (bận)'); }).join(', ');
                        row.appendChild(line(user.slots.length === 0 ? 'text-success' : 'text-danger', text));
                        table.appendChild(row);
                    });
                    var heading = line('small text-muted mb-1', 'Ngày ' + start.slice(0, 10).split('-').reverse().join('/') + ' (giờ Việt Nam)');
                    availabilityResult.replaceChildren(heading, table);
                })
                .catch(function () {
                    availabilityResult.replaceChildren(line('alert alert-danger py-2 mb-0', 'Không tải được lịch, vui lòng thử lại.'));
                });
        });
    }

    // Chương trình họp ban đầu (chỉ khi tạo)
    var agenda = document.getElementById('agendaRows');
    if (agenda) {
        function addRow(value) {
            var row = document.createElement('div');
            row.className = 'input-group';
            var input = document.createElement('input');
            input.type = 'text';
            input.name = 'AgendaTitles';
            input.className = 'form-control';
            input.maxLength = 200;
            input.placeholder = 'Nội dung mục chương trình';
            input.value = value || '';
            var remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'btn btn-outline-secondary';
            remove.textContent = 'Bỏ';
            remove.addEventListener('click', function () { row.remove(); });
            row.append(input, remove);
            agenda.appendChild(row);
        }
        var initial = [];
        try { initial = JSON.parse(agenda.dataset.initial || '[]'); } catch (e) { initial = []; }
        initial.forEach(addRow);
        document.getElementById('addAgendaRow').addEventListener('click', function () { addRow(''); });
    }
})();
