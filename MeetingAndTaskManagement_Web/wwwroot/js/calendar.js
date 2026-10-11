// Lịch cá nhân (SCR-06, FR-CAL-01 → 04). Lịch chạy ở chế độ UTC nhưng mọi giờ là giờ Việt Nam (UTC+7) nên
// ngày giờ hiển thị luôn đúng, không phụ thuộc múi giờ của trình duyệt.
(function () {
    var container = document.getElementById('calendar');
    if (!container) {
        return;
    }

    var VIETNAM_OFFSET_MS = 7 * 60 * 60 * 1000;
    var message = document.getElementById('calendarMessage');
    var tokenInput = document.querySelector('#calendarToken input[name="__RequestVerificationToken"]');
    var modalElement = document.getElementById('calendarEventModal');
    var modal = new bootstrap.Modal(modalElement);
    var isNarrow = function () { return window.innerWidth < 768; };

    function showMessage(text) {
        message.textContent = text;
        message.classList.remove('d-none');
        clearTimeout(showMessage.timer);
        showMessage.timer = setTimeout(function () { message.classList.add('d-none'); }, 8000);
    }

    // Giờ Việt Nam hiện tại, biểu diễn như một "Date UTC" để so sánh với các mốc của lịch
    function nowInVietnam() {
        return new Date(Date.now() + VIETNAM_OFFSET_MS);
    }

    function toLocalString(date) {
        return date.toISOString().slice(0, 16);
    }

    function toolbars() {
        if (isNarrow()) {
            return {
                header: { left: 'prev,next', center: 'title', right: 'today' },
                footer: { center: 'listWeek,timeGridDay,dayGridMonth' }
            };
        }
        return {
            header: { left: 'prev,next today', center: 'title', right: 'dayGridMonth,timeGridWeek,timeGridDay,listWeek' },
            footer: false
        };
    }

    var initialToolbars = toolbars();

    var calendar = new FullCalendar.Calendar(container, {
        locale: 'vi',
        timeZone: 'UTC',
        firstDay: 1,
        initialView: isNarrow() ? 'listWeek' : 'timeGridWeek',
        headerToolbar: initialToolbars.header,
        footerToolbar: initialToolbars.footer,
        height: 'auto',
        nowIndicator: true,
        navLinks: true,
        selectable: true,
        selectMirror: true,
        dayMaxEvents: 3,
        slotMinTime: '06:00:00',
        slotMaxTime: '21:00:00',
        scrollTime: '07:30:00',
        eventTimeFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        slotLabelFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        buttonText: { today: 'Hôm nay', month: 'Tháng', week: 'Tuần', day: 'Ngày', list: 'Danh sách' },
        noEventsText: 'Không có cuộc họp hoặc hạn chót trong khoảng này',
        events: function (info, success, failure) {
            fetch('/ajax/calendar/events?start=' + encodeURIComponent(info.startStr) + '&end=' + encodeURIComponent(info.endStr),
                { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
                .then(function (response) { return response.ok ? response.json() : Promise.reject(response); })
                .then(success)
                .catch(function (error) {
                    showMessage('Không tải được lịch, vui lòng thử lại.');
                    failure(error);
                });
        },

        // FR-CAL-02: tóm tắt ngay trên lịch, dữ liệu có sẵn trong kết quả nên không gọi thêm API
        eventClick: function (info) {
            info.jsEvent.preventDefault();
            var props = info.event.extendedProps;
            document.getElementById('calendarEventTitle').textContent = info.event.title;
            var body = document.getElementById('calendarEventBody');
            body.replaceChildren();
            (props.summary || []).forEach(function (row) {
                var term = document.createElement('dt');
                term.className = 'col-5 col-sm-4';
                term.textContent = row.label;
                var detail = document.createElement('dd');
                detail.className = 'col-7 col-sm-8 text-break';
                detail.textContent = row.value;
                body.append(term, detail);
            });
            var link = document.getElementById('calendarEventLink');
            link.href = props.link;
            link.textContent = props.kind === 'Task' ? 'Xem công việc' : 'Xem cuộc họp';
            modal.show();
        },

        // FR-CAL-03: kéo thả để dời giờ; lỗi hoặc cảnh báo thì đưa sự kiện về chỗ cũ kèm thông báo
        eventDrop: moveEvent,
        eventResize: moveEvent,

        // FR-CAL-04: chọn khung giờ trống để tạo cuộc họp
        select: function (info) {
            var start = info.start;
            var end = info.end;
            if (info.allDay) {
                // Chế độ tháng: chọn một ngày thì 09:00 – 10:00 của ngày đó
                start = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth(), start.getUTCDate(), 9, 0));
                end = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth(), start.getUTCDate(), 10, 0));
            }
            calendar.unselect();
            if (start < nowInVietnam()) {
                showMessage('Không thể tạo cuộc họp trong quá khứ.');
                return;
            }
            window.location.href = container.dataset.createUrl + '?start=' + encodeURIComponent(toLocalString(start)) + '&end=' + encodeURIComponent(toLocalString(end));
        }
    });

    function moveEvent(info) {
        var props = info.event.extendedProps;
        if (props.kind !== 'Meeting' || !info.event.start || !info.event.end) {
            info.revert();
            return;
        }
        fetch(container.dataset.moveUrl.replace('{id}', props.entityId), {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', 'Accept': 'application/json', 'RequestVerificationToken': tokenInput ? tokenInput.value : '' },
            body: JSON.stringify({ start: toLocalString(info.event.start), end: toLocalString(info.event.end) })
        })
            .then(function (response) {
                if (response.ok) { return; }
                return response.json().catch(function () { return {}; }).then(function (data) {
                    info.revert();
                    showMessage(data.message || 'Không dời được lịch cuộc họp.');
                });
            })
            .catch(function () {
                info.revert();
                showMessage('Không dời được lịch cuộc họp, vui lòng thử lại.');
            });
    }

    calendar.render();

    var wasNarrow = isNarrow();
    window.addEventListener('resize', function () {
        if (isNarrow() !== wasNarrow) {
            wasNarrow = isNarrow();
            var bars = toolbars();
            calendar.setOption('headerToolbar', bars.header);
            calendar.setOption('footerToolbar', bars.footer);
            calendar.changeView(wasNarrow ? 'listWeek' : 'timeGridWeek');
        }
    });
})();
