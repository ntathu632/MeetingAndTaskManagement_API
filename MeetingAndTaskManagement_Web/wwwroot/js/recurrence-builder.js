// Bộ dựng quy tắc lặp lại (FR-MTG-14, BR-MTG-12): tạo chuỗi RRULE vào ô ẩn #recurrenceRule
(function () {
    var freq = document.getElementById('recurrenceFreq');
    var rule = document.getElementById('recurrenceRule');
    var startInput = document.querySelector('[name="StartLocal"]');
    if (!freq || !rule || !startInput) {
        return;
    }

    var detail = document.getElementById('recurrenceDetail');
    var intervalRow = document.getElementById('recurrenceIntervalRow');
    var interval = document.getElementById('recurrenceInterval');
    var unit = document.getElementById('recurrenceUnit');
    var weekdays = document.getElementById('recurrenceWeekdays');
    var end = document.getElementById('recurrenceEnd');
    var count = document.getElementById('recurrenceCount');
    var until = document.getElementById('recurrenceUntil');
    var countWrap = document.getElementById('recurrenceCountWrap');
    var untilWrap = document.getElementById('recurrenceUntilWrap');
    var summary = document.getElementById('recurrenceSummary');
    var draftButton = document.querySelector('button[name="SubmitAction"][value="draft"]');

    var CODES = ['SU', 'MO', 'TU', 'WE', 'TH', 'FR', 'SA'];
    var NAMES = { MO: 'Thứ Hai', TU: 'Thứ Ba', WE: 'Thứ Tư', TH: 'Thứ Năm', FR: 'Thứ Sáu', SA: 'Thứ Bảy', SU: 'Chủ nhật' };
    var WORKDAYS = ['MO', 'TU', 'WE', 'TH', 'FR'];

    // Ngày của buổi đầu tiên (giờ Việt Nam đã nhập sẵn trong ô, nên không đổi múi giờ)
    function startParts() {
        var match = /^(\d{4})-(\d{2})-(\d{2})/.exec(startInput.value || '');
        if (!match) { return null; }
        var year = +match[1], month = +match[2], day = +match[3];
        var date = new Date(Date.UTC(year, month - 1, day));
        return { year: year, month: month, day: day, weekday: CODES[date.getUTCDay()], daysInMonth: new Date(Date.UTC(year, month, 0)).getUTCDate() };
    }

    // Thứ thứ n trong tháng của buổi đầu tiên: thứ 1–4, hoặc cuối cùng nếu là thứ thứ 5
    function nth(parts) {
        var n = Math.ceil(parts.day / 7);
        return n > 4 ? -1 : n;
    }

    function pad(value) { return String(value).padStart(2, '0'); }

    function selectedWeekdays(parts) {
        var list = [];
        weekdays.querySelectorAll('[data-weekday]').forEach(function (box) {
            if (box.checked || (parts && box.dataset.weekday === parts.weekday)) { list.push(box.dataset.weekday); }
        });
        return CODES.slice(1).concat(CODES[0]).filter(function (code) { return list.indexOf(code) >= 0; });
    }

    function build() {
        var kind = freq.value;
        var parts = startParts();
        if (!kind || !parts) { return ''; }

        var items = [];
        var n = Math.max(1, Math.min(52, parseInt(interval.value, 10) || 1));
        var text;
        if (kind === 'DAILY') {
            items.push('FREQ=DAILY', 'INTERVAL=' + n);
            text = n === 1 ? 'Hằng ngày' : 'Mỗi ' + n + ' ngày';
        } else if (kind === 'WEEKLY') {
            var days = selectedWeekdays(parts);
            items.push('FREQ=WEEKLY', 'INTERVAL=' + n, 'BYDAY=' + days.join(','));
            text = (n === 1 ? 'Hằng tuần' : 'Mỗi ' + n + ' tuần') + ' vào ' + days.map(function (d) { return NAMES[d]; }).join(', ');
        } else if (kind === 'WORKDAYS') {
            items.push('FREQ=WEEKLY', 'BYDAY=' + WORKDAYS.join(','));
            text = 'Mỗi ngày làm việc (Thứ Hai đến Thứ Sáu)';
        } else if (kind === 'MONTHLY_DAY') {
            items.push('FREQ=MONTHLY', 'INTERVAL=' + n, 'BYMONTHDAY=' + parts.day);
            text = (n === 1 ? 'Hằng tháng' : 'Mỗi ' + n + ' tháng') + ' vào ngày ' + parts.day;
            if (parts.day > 28) { text += ' (tháng không có ngày này sẽ bỏ qua)'; }
        } else {
            var position = nth(parts);
            items.push('FREQ=MONTHLY', 'INTERVAL=' + n, 'BYDAY=' + position + parts.weekday);
            text = (n === 1 ? 'Hằng tháng' : 'Mỗi ' + n + ' tháng') + ' vào ' + NAMES[parts.weekday] + ' ' + (position === -1 ? 'cuối cùng' : 'thứ ' + position) + ' của tháng';
        }

        if (end.value === 'COUNT') {
            var total = Math.max(1, Math.min(200, parseInt(count.value, 10) || 1));
            items.push('COUNT=' + total);
            text += ', ' + total + ' buổi';
        } else {
            if (!until.value) { summary.textContent = 'Vui lòng chọn ngày kết thúc chuỗi.'; return ''; }
            items.push('UNTIL=' + until.value.replace(/-/g, ''));
            text += ', đến hết ngày ' + until.value.split('-').reverse().join('/');
        }
        if (kind === 'WORKDAYS' && WORKDAYS.indexOf(parts.weekday) < 0) {
            summary.textContent = text + '. Buổi đầu tiên phải rơi vào một ngày làm việc.';
        } else {
            summary.textContent = text + '. Buổi đầu tiên: ' + pad(parts.day) + '/' + pad(parts.month) + '/' + parts.year + '.';
        }
        return items.join(';');
    }

    function sync() {
        var kind = freq.value;
        var parts = startParts();
        detail.classList.toggle('d-none', !kind);
        intervalRow.classList.toggle('d-none', kind === 'WORKDAYS');
        weekdays.classList.toggle('d-none', kind !== 'WEEKLY');
        unit.textContent = kind === 'WEEKLY' ? 'tuần' : (kind === 'MONTHLY_DAY' || kind === 'MONTHLY_NTH') ? 'tháng' : 'ngày';
        countWrap.classList.toggle('d-none', end.value !== 'COUNT');
        untilWrap.classList.toggle('d-none', end.value !== 'UNTIL');

        // Thứ của buổi đầu tiên luôn nằm trong quy tắc nên được chọn sẵn và khóa
        weekdays.querySelectorAll('[data-weekday]').forEach(function (box) {
            var isStart = parts && box.dataset.weekday === parts.weekday;
            if (isStart) { box.checked = true; }
            box.disabled = !!isStart;
        });

        rule.value = build();
        if (!kind) { summary.textContent = ''; }
        if (draftButton) {
            draftButton.disabled = !!rule.value;
            draftButton.title = rule.value ? 'Cuộc họp lặp lại không lưu nháp được' : '';
        }
    }

    // Khôi phục từ quy tắc đã gửi khi form bị trả về do lỗi
    function restore(value) {
        if (!value) { return; }
        var map = {};
        value.split(';').forEach(function (token) {
            var pair = token.split('=');
            map[pair[0]] = pair[1];
        });
        var byDay = map.BYDAY || '';
        if (map.FREQ === 'DAILY') { freq.value = 'DAILY'; }
        else if (map.FREQ === 'MONTHLY') { freq.value = map.BYMONTHDAY ? 'MONTHLY_DAY' : 'MONTHLY_NTH'; }
        else if (map.FREQ === 'WEEKLY') {
            freq.value = byDay === WORKDAYS.join(',') && !map.INTERVAL ? 'WORKDAYS' : 'WEEKLY';
            byDay.split(',').forEach(function (code) {
                var box = weekdays.querySelector('[data-weekday="' + code + '"]');
                if (box) { box.checked = true; }
            });
        }
        interval.value = map.INTERVAL || 1;
        if (map.UNTIL) {
            end.value = 'UNTIL';
            until.value = map.UNTIL.slice(0, 4) + '-' + map.UNTIL.slice(4, 6) + '-' + map.UNTIL.slice(6, 8);
        } else if (map.COUNT) {
            count.value = map.COUNT;
        }
    }

    [freq, interval, end, count, until, startInput].forEach(function (control) {
        control.addEventListener('change', sync);
    });
    interval.addEventListener('input', sync);
    count.addEventListener('input', sync);
    weekdays.addEventListener('change', sync);

    restore(rule.value);
    sync();
})();
