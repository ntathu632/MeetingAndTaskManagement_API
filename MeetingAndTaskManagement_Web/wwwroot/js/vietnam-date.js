(function () {
    // Ô chọn ngày hiển thị và nhập theo dd/mm/yyyy, không phụ thuộc ngôn ngữ của trình duyệt.
    // Ô gốc (type="date") vẫn giữ id, tên và giá trị yyyy-MM-dd để gửi biểu mẫu và để mã khác đọc như cũ.
    var valueDescriptor = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
    var calendarIcon = '<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" viewBox="0 0 24 24" aria-hidden="true"><rect x="3.5" y="5" width="17" height="15" rx="2.5"></rect><path d="M3.5 10h17M8 3v4M16 3v4"></path></svg>';

    function isValidDate(day, month, year) {
        var date = new Date(0);
        date.setUTCFullYear(year, month - 1, day);
        return year >= 1 && date.getUTCFullYear() === year && date.getUTCMonth() === month - 1 && date.getUTCDate() === day;
    }

    document.querySelectorAll('input[type="date"]').forEach(function (input) {
        var originalId = input.id;
        var group = document.createElement('div');
        group.className = 'vn-date';
        var display = document.createElement('input');
        display.type = 'text';
        display.className = input.className;
        display.placeholder = 'dd/mm/yyyy';
        display.maxLength = 10;
        display.inputMode = 'numeric';
        display.autocomplete = 'off';
        display.required = input.required || input.dataset.valRequired != null;
        display.setAttribute('aria-label', input.getAttribute('aria-label') || '');
        if (!display.getAttribute('aria-label')) { display.removeAttribute('aria-label'); }
        if (originalId) {
            display.id = originalId + 'Text';
            document.querySelectorAll('label[for="' + originalId + '"]').forEach(function (label) { label.htmlFor = display.id; });
        }

        input.before(group);
        group.appendChild(display);
        group.appendChild(input);
        input.classList.add('vn-date-native');
        input.tabIndex = -1;
        input.required = false;

        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'vn-date-btn';
        button.setAttribute('aria-label', 'Chọn ngày');
        button.innerHTML = calendarIcon;
        group.appendChild(button);

        function render() {
            var parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(valueDescriptor.get.call(input));
            display.value = parts ? parts[3] + '/' + parts[2] + '/' + parts[1] : '';
            display.setCustomValidity('');
        }

        // Mã khác gán input.value (ví dụ nạp lại ngày kết thúc chuỗi họp) thì ô hiển thị cập nhật theo
        Object.defineProperty(input, 'value', {
            configurable: true,
            get: function () { return valueDescriptor.get.call(input); },
            set: function (v) { valueDescriptor.set.call(input, v); render(); }
        });

        display.addEventListener('input', function (event) {
            if (event.inputType && event.inputType.indexOf('delete') === 0) {
                // đang xóa thì không tự chèn dấu gạch chéo
            } else {
                var digits = display.value.replace(/\D/g, '').slice(0, 8);
                display.value = digits.length > 4 ? digits.slice(0, 2) + '/' + digits.slice(2, 4) + '/' + digits.slice(4)
                    : digits.length > 2 ? digits.slice(0, 2) + '/' + digits.slice(2) : digits;
            }
            var parts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(display.value.trim());
            var valid = !!parts && isValidDate(+parts[1], +parts[2], +parts[3]);
            valueDescriptor.set.call(input, valid ? parts[3] + '-' + parts[2] + '-' + parts[1] : '');
            display.setCustomValidity(valid || !display.value ? '' : 'Nhập ngày hợp lệ theo dd/mm/yyyy.');
            input.dispatchEvent(new Event('change', { bubbles: true }));
        });
        input.addEventListener('change', function () {
            // Chọn từ lịch của trình duyệt
            if (document.activeElement !== display) { render(); }
        });
        button.addEventListener('click', function () {
            if (typeof input.showPicker === 'function') {
                try { input.showPicker(); } catch (e) { display.focus(); }
            } else { display.focus(); }
        });
        render();
    });
})();
