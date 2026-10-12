// Trang chủ: "Đặt phòng nhanh" ghép ngày + giờ thành Start / End (giờ Việt Nam) cho trang tìm phòng trống
(function () {
    var form = document.getElementById('quickBookForm');
    if (!form) {
        return;
    }

    var date = document.getElementById('quickDate');
    var start = document.getElementById('quickStart');
    var end = document.getElementById('quickEnd');
    var error = document.getElementById('quickBookError');
    var timeButton = document.getElementById('quickTimeButton');

    // Ô "Thời gian" luôn hiện khoảng giờ đang chọn, ví dụ 10:00 - 11:00
    function refreshTime() {
        timeButton.textContent = start.value + ' - ' + end.value;
    }

    // Chọn giờ bắt đầu thì giờ kết thúc tự lùi về sau 1 giờ nếu đang không hợp lệ
    start.addEventListener('change', function () {
        if (end.value <= start.value) {
            var options = Array.prototype.map.call(end.options, function (option) { return option.value; });
            var minutes = parseInt(start.value.slice(0, 2), 10) * 60 + parseInt(start.value.slice(3), 10) + 60;
            var wanted = String(Math.floor(minutes / 60)).padStart(2, '0') + ':' + String(minutes % 60).padStart(2, '0');
            end.value = options.indexOf(wanted) >= 0 ? wanted : options[options.length - 1];
        }
        error.classList.add('d-none');
        refreshTime();
    });

    end.addEventListener('change', function () {
        error.classList.add('d-none');
        refreshTime();
    });

    form.addEventListener('submit', function (event) {
        if (end.value <= start.value) {
            event.preventDefault();
            error.textContent = 'Giờ kết thúc phải sau giờ bắt đầu.';
            error.classList.remove('d-none');
            return;
        }
        form.elements['Start'].value = date.value + 'T' + start.value;
        form.elements['End'].value = date.value + 'T' + end.value;
    });
})();

// "Thiết bị cần thiết": nhãn của nút liệt kê các thiết bị đã chọn
(function () {
    var button = document.getElementById('quickEquipmentButton');
    var menu = document.getElementById('quickEquipmentMenu');
    if (!button || !menu) {
        return;
    }

    function refresh() {
        var names = Array.prototype.map.call(menu.querySelectorAll('input:checked'), function (input) { return input.dataset.label; });
        button.textContent = names.length > 0 ? names.join(', ') : button.dataset.emptyLabel;
    }
    menu.addEventListener('change', refresh);
    refresh();
})();
