(function () {
    // Ngày giờ Việt Nam không phụ thuộc thiết lập vùng của trình duyệt.
    document.querySelectorAll('[data-vietnam-datetime]').forEach(function (input) {
        var name = input.name;
        if (!input) { return; }
        var group = document.createElement('div');
        group.className = 'input-group';
        var display = document.createElement('input');
        display.type = 'text';
        display.id = input.id;
        display.className = 'form-control';
        display.placeholder = 'dd/mm/yyyy HH:mm';
        display.required = input.required || input.dataset.valRequired != null;
        display.autocomplete = 'off';
        display.setAttribute('aria-describedby', name + 'Format');
        input.id += 'Native';
        input.before(group);
        group.appendChild(display);
        input.classList.add('visually-hidden');
        input.tabIndex = -1;
        input.required = false;
        input.step = 'any';
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'btn btn-outline-secondary';
        var icon = document.createElement('i');
        icon.className = 'far fa-calendar-alt';
        icon.setAttribute('aria-hidden', 'true');
        button.appendChild(icon);
        button.setAttribute('aria-label', 'Chọn ngày và giờ');
        group.appendChild(button);
        var hint = document.createElement('span');
        hint.id = name + 'Format';
        hint.className = 'visually-hidden';
        hint.textContent = 'Ngày/tháng/năm, giờ 24 tiếng. Ví dụ: 24/10/2026 00:30.';
        group.after(hint);

        function render() {
            var parts = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(input.value);
            display.value = parts ? parts[3] + '/' + parts[2] + '/' + parts[1] + ' ' + parts[4] + ':' + parts[5] : '';
            display.setCustomValidity('');
        }
        display.addEventListener('input', function () {
            var parts = /^(\d{2})\/(\d{2})\/(\d{4})\s+(\d{2}):(\d{2})$/.exec(display.value.trim());
            var valid = false;
            if (parts) {
                var date = new Date(0);
                date.setUTCFullYear(+parts[3], +parts[2] - 1, +parts[1]);
                valid = +parts[3] >= 1 && date.getUTCFullYear() === +parts[3] &&
                    date.getUTCMonth() === +parts[2] - 1 && date.getUTCDate() === +parts[1] &&
                    +parts[4] < 24 && +parts[5] < 60;
            }
            input.value = valid ? parts[3] + '-' + parts[2] + '-' + parts[1] + 'T' + parts[4] + ':' + parts[5] : '';
            display.setCustomValidity(valid || !display.value ? '' : 'Nhập ngày giờ hợp lệ theo dd/mm/yyyy HH:mm.');
            input.dispatchEvent(new Event('change', { bubbles: true }));
        });
        input.addEventListener('input', render);
        button.addEventListener('click', function () {
            if (typeof input.showPicker === 'function') {
                try { input.showPicker(); } catch (e) { display.focus(); }
            } else { display.focus(); }
        });
        render();
    });

})();
