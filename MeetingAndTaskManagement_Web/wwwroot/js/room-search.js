(function () {
    document.querySelectorAll('[data-room-search]').forEach(function (form) {
        var date = form.querySelector('[data-search-date]');
        var start = form.querySelector('[data-search-start]');
        var end = form.querySelector('[data-search-end]');
        var error = form.querySelector('.room-search-error');
        var endEdited = false;
        var dayOffset = form.elements.End.value && form.elements.Start.value && form.elements.End.value.slice(0, 10) !== form.elements.Start.value.slice(0, 10) ? 1 : 0;
        function parseDate(value) {
            var parts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(value);
            if (!parts) { return null; }
            var d = new Date(0); d.setUTCFullYear(+parts[3], +parts[2] - 1, +parts[1]);
            return +parts[3] > 0 && d.getUTCFullYear() === +parts[3] && d.getUTCMonth() === +parts[2] - 1 && d.getUTCDate() === +parts[1] ? d : null;
        }
        function validTime(value) { return /^([01]\d|2[0-3]):[0-5]\d$/.test(value); }
        function timeLabel() {
            form.querySelector('[data-search-time-label]').textContent = start.value && end.value ? start.value + ' - ' + end.value : 'Chọn giờ';
        }
        start.addEventListener('input', timeLabel);
        end.addEventListener('input', timeLabel);
        timeLabel();
        [start, end].forEach(function (input) {
            var group = document.createElement('div'); group.className = 'input-group'; input.before(group); group.appendChild(input);
            var native = document.createElement('input'); native.type = 'time'; native.step = '60'; native.className = 'visually-hidden'; native.tabIndex = -1;
            native.setAttribute('aria-label', input === start ? 'Chọn giờ bắt đầu' : 'Chọn giờ kết thúc');
            var button = document.createElement('button'); button.type = 'button'; button.className = 'btn btn-outline-secondary'; button.setAttribute('aria-label', native.getAttribute('aria-label'));
            var icon = document.createElement('i'); icon.className = 'far fa-clock'; icon.setAttribute('aria-hidden', 'true'); button.appendChild(icon); group.append(button); group.after(native);
            button.addEventListener('click', function () { native.value = validTime(input.value) ? input.value : ''; try { native.showPicker(); } catch (_) { input.focus(); } });
            native.addEventListener('change', function () { input.value = native.value; input.dispatchEvent(new Event('input', { bubbles: true })); input.dispatchEvent(new Event('change', { bubbles: true })); });
        });
        var picker = document.createElement('input');
        picker.type = 'date'; picker.className = 'visually-hidden'; picker.tabIndex = -1;
        picker.setAttribute('aria-label', 'Chọn ngày'); date.parentElement.after(picker);
        form.querySelector('[data-date-picker]').addEventListener('click', function () {
            var d = parseDate(date.value); picker.value = d ? d.toISOString().slice(0, 10) : '';
            try { picker.showPicker(); } catch (_) { date.focus(); }
        });
        picker.addEventListener('change', function () { var p = picker.value.split('-'); date.value = p.length === 3 ? p[2] + '/' + p[1] + '/' + p[0] : ''; });
        start.addEventListener('change', function () {
            if (!endEdited && validTime(start.value)) {
                var minutes = (+start.value.slice(0, 2) * 60 + +start.value.slice(3)) + 60;
                dayOffset = minutes >= 1440 ? 1 : 0;
                end.value = String(Math.floor(minutes / 60) % 24).padStart(2, '0') + ':' + String(minutes % 60).padStart(2, '0');
                timeLabel();
            }
        });
        end.addEventListener('input', function () { endEdited = !!end.value; dayOffset = 0; });
        function equipmentLabel() {
            var names = Array.from(form.querySelectorAll('[name="EquipmentIds"]:checked')).map(function (e) { return e.dataset.label; });
            var button = form.querySelector('[data-equipment-label]'); button.textContent = names.length ? names.join(', ') : 'Không yêu cầu'; button.title = button.textContent;
        }
        form.addEventListener('change', equipmentLabel); equipmentLabel();
        form.addEventListener('submit', function (event) {
            error.textContent = '';
            var d = parseDate(date.value.trim());
            if (!date.value && !start.value && !end.value) { form.elements.Start.value = ''; form.elements.End.value = ''; return; }
            if (!d || !validTime(start.value) || !validTime(end.value) || (start.value === end.value && !dayOffset)) {
                event.preventDefault(); error.textContent = 'Nhập ngày hợp lệ theo dd/mm/yyyy và giờ theo HH:mm; bắt đầu và kết thúc phải khác nhau.'; return;
            }
            form.elements.Start.value = d.toISOString().slice(0, 10) + 'T' + start.value;
            if (end.value < start.value || dayOffset) { d.setUTCDate(d.getUTCDate() + 1); }
            form.elements.End.value = d.toISOString().slice(0, 10) + 'T' + end.value;
        });
    });
})();
