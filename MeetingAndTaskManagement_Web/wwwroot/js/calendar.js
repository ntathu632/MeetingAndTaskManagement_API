// Lịch cá nhân (SCR-06, FR-CAL-01 → 04). Lịch chạy ở chế độ UTC nhưng mọi giờ là giờ Việt Nam (UTC+7) nên
// ngày giờ hiển thị luôn đúng, không phụ thuộc múi giờ của trình duyệt.
(function () {
    var container = document.getElementById('calendar');
    if (!container) {
        return;
    }

    var VIETNAM_OFFSET_MS = 7 * 60 * 60 * 1000;
    var TONES = 5;
    var message = document.getElementById('calendarMessage');
    var tokenInput = document.querySelector('#calendarToken input[name="__RequestVerificationToken"]');
    var state = { room: '', status: '' };
    var selectedEl = null;
    var allDayVisible = false;
    var isNarrow = function () { return window.innerWidth < 768; };

    // Chiều cao lịch theo cửa sổ (lịch tự cuộn bên trong); điện thoại thì cao tự nhiên
    function calendarHeight() { return isNarrow() ? 'auto' : Math.max(520, window.innerHeight - 290); }

    // ---------- Hỗ trợ ----------
    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) { node.className = className; }
        if (text != null) { node.textContent = text; }
        return node;
    }

    function pad(n) { return String(n).padStart(2, '0'); }

    // Ngày dạng yyyy-MM-dd từ một Date UTC
    function ymd(date) { return date.getUTCFullYear() + '-' + pad(date.getUTCMonth() + 1) + '-' + pad(date.getUTCDate()); }

    // Giờ Việt Nam hiện tại, biểu diễn như một "Date UTC" để so sánh với các mốc của lịch
    function nowInVietnam() { return new Date(Date.now() + VIETNAM_OFFSET_MS); }

    function toLocalString(date) { return date.toISOString().slice(0, 16); }

    function weekdayName(date) { return date.getUTCDay() === 0 ? 'Chủ nhật' : 'Thứ ' + (date.getUTCDay() + 1); }

    function showMessage(text) {
        message.textContent = text;
        message.classList.remove('d-none');
        clearTimeout(showMessage.timer);
        showMessage.timer = setTimeout(function () { message.classList.add('d-none'); }, 8000);
    }

    // Màu theo phòng: cùng một phòng luôn cùng một màu
    function toneOf(name) {
        if (!name) { return 0; }
        var hash = 0;
        for (var i = 0; i < name.length; i++) { hash = (hash * 31 + name.charCodeAt(i)) % 9973; }
        return hash % TONES;
    }

    function fetchEvents(startStr, endStr) {
        return fetch(container.dataset.eventsUrl + '?start=' + encodeURIComponent(startStr) + '&end=' + encodeURIComponent(endStr),
            { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (response) { return response.ok ? response.json() : Promise.reject(response); });
    }

    // ---------- Lịch chính ----------
    var calendar = new FullCalendar.Calendar(container, {
        locale: 'vi',
        timeZone: 'UTC',
        firstDay: 1,
        initialView: isNarrow() ? 'listWeek' : 'timeGridWeek',
        headerToolbar: false,
        height: calendarHeight(),
        nowIndicator: true,
        navLinks: false,
        selectable: true,
        selectMirror: true,
        dayMaxEvents: 3,
        allDaySlot: false,
        allDayText: 'Cả ngày',
        slotMinTime: '06:00:00',
        slotMaxTime: '21:00:00',
        scrollTime: '07:30:00',
        eventTimeFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        slotLabelFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        noEventsText: 'Không có cuộc họp hoặc hạn chót trong khoảng này',
        events: function (info, success, failure) {
            fetchEvents(info.startStr, info.endStr)
                .then(function (events) {
                    success(events.filter(function (e) {
                        var props = e.extendedProps || {};
                        var isMeeting = props.kind === 'Meeting' || props.kind === 'RoomBooking';
                        if (state.room && !(isMeeting && props.roomName === state.room)) { return false; }
                        if (state.status && !(isMeeting && props.status === state.status)) { return false; }
                        return true;
                    }));
                })
                .catch(function (error) {
                    showMessage('Không tải được lịch, vui lòng thử lại.');
                    failure(error);
                });
        },

        // Tên thứ và ngày ở đầu cột như mẫu: "Thứ 5" kèm "24/04"
        dayHeaderContent: function (arg) {
            var wrap = el('div', 'ms-dayhead');
            wrap.appendChild(el('span', 'ms-dayhead-name', weekdayName(arg.date)));
            if (arg.view.type !== 'dayGridMonth') {
                wrap.appendChild(el('span', 'ms-dayhead-date', pad(arg.date.getUTCDate()) + '/' + pad(arg.date.getUTCMonth() + 1)));
            }
            return { domNodes: [wrap] };
        },

        eventClassNames: function (arg) {
            var props = arg.event.extendedProps;
            return props.kind === 'Meeting' || props.kind === 'RoomBooking' ? ['cal-tone-' + toneOf(props.roomName)] : [];
        },

        // Nội dung ô sự kiện: giờ, tên, phòng (chế độ tháng gọn hơn)
        eventContent: function (arg) {
            var props = arg.event.extendedProps;
            var wrap = el('div', 'ms-ev');
            if (arg.timeText && !arg.event.allDay) { wrap.appendChild(el('div', 'ms-ev-time', arg.timeText)); }
            wrap.appendChild(el('div', 'ms-ev-title', arg.event.title));
            if (props.roomName && arg.view.type !== 'dayGridMonth') { wrap.appendChild(el('div', 'ms-ev-room', props.roomName)); }
            return { domNodes: [wrap] };
        },

        // FR-CAL-02: bấm vào sự kiện thì khung bên phải hiện chi tiết
        eventClick: function (info) {
            info.jsEvent.preventDefault();
            if (selectedEl) { selectedEl.classList.remove('ms-ev-selected'); }
            selectedEl = info.el;
            selectedEl.classList.add('ms-ev-selected');
            var props = info.event.extendedProps;
            if (props.kind === 'RoomBooking') {
                window.location.href = props.link;
            } else if (props.kind === 'Meeting') {
                showMeeting(props.entityId);
            } else {
                showTask(info.event.title, props);
            }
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
        },

        // Hàng "Cả ngày" chỉ dành cho hạn chót công việc nên chỉ hiện khi khoảng đang xem có hạn chót
        eventsSet: function (events) {
            var hasAllDay = events.some(function (e) { return e.allDay; });
            if (hasAllDay !== allDayVisible) {
                allDayVisible = hasAllDay;
                calendar.setOption("allDaySlot", hasAllDay);
            }
        },

        datesSet: function (info) { syncToolbar(info); }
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
                if (response.ok) { loadToday(); return; }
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

    // ---------- Thanh công cụ riêng ----------
    var rangeTitle = document.getElementById('calRange');
    var viewButtons = document.querySelectorAll('.ms-seg-btn');

    function syncToolbar(info) {
        var start = info.view.currentStart;
        var endInclusive = new Date(info.view.currentEnd.getTime() - 86400000);
        var type = info.view.type;
        var text;
        if (type === 'dayGridMonth') {
            text = 'Tháng ' + (start.getUTCMonth() + 1) + ', ' + start.getUTCFullYear();
        } else if (type === 'timeGridDay') {
            text = weekdayName(start) + ', ' + start.getUTCDate() + ' Tháng ' + (start.getUTCMonth() + 1) + ', ' + start.getUTCFullYear();
        } else {
            var sameMonth = start.getUTCMonth() === endInclusive.getUTCMonth();
            text = start.getUTCDate() + (sameMonth ? '' : ' Tháng ' + (start.getUTCMonth() + 1)) + ' - ' + endInclusive.getUTCDate()
                + ' Tháng ' + (endInclusive.getUTCMonth() + 1) + ', ' + endInclusive.getUTCFullYear();
        }
        rangeTitle.textContent = text;
        viewButtons.forEach(function (button) {
            var active = button.dataset.view === type;
            button.classList.toggle('active', active);
            button.setAttribute('aria-pressed', active ? 'true' : 'false');
        });
        var current = calendar.getDate();
        mini.month = new Date(Date.UTC(current.getUTCFullYear(), current.getUTCMonth(), 1));
        renderMini();
    }

    document.getElementById('calToday').addEventListener('click', function () { calendar.today(); });
    document.getElementById('calPrev').addEventListener('click', function () { calendar.prev(); });
    document.getElementById('calNext').addEventListener('click', function () { calendar.next(); });
    viewButtons.forEach(function (button) {
        button.addEventListener('click', function () { calendar.changeView(button.dataset.view); });
    });

    // ---------- Lịch tháng nhỏ ----------
    var mini = { month: new Date(Date.UTC(nowInVietnam().getUTCFullYear(), nowInVietnam().getUTCMonth(), 1)) };
    var miniGrid = document.getElementById('miniGrid');
    var miniTitle = document.getElementById('miniTitle');

    function renderMini() {
        var first = mini.month;
        miniTitle.textContent = 'Tháng ' + (first.getUTCMonth() + 1) + ', ' + first.getUTCFullYear();
        miniGrid.replaceChildren();
        ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'].forEach(function (name) { miniGrid.appendChild(el('span', 'ms-mini-dow', name)); });

        var offset = (first.getUTCDay() + 6) % 7;
        var cursor = new Date(first.getTime() - offset * 86400000);
        var today = ymd(nowInVietnam());
        var selected = ymd(calendar.getDate());
        for (var i = 0; i < 42; i++) {
            var key = ymd(cursor);
            var button = el('button', 'ms-mini-day', String(cursor.getUTCDate()));
            button.type = 'button';
            button.dataset.date = key;
            if (cursor.getUTCMonth() !== first.getUTCMonth()) { button.classList.add('is-other'); }
            if (key === today) { button.classList.add('is-today'); }
            if (key === selected) { button.classList.add('is-selected'); }
            button.setAttribute('aria-label', cursor.getUTCDate() + '/' + (cursor.getUTCMonth() + 1) + '/' + cursor.getUTCFullYear());
            miniGrid.appendChild(button);
            cursor = new Date(cursor.getTime() + 86400000);
        }
    }

    miniGrid.addEventListener('click', function (event) {
        var button = event.target.closest('.ms-mini-day');
        if (button) { calendar.gotoDate(button.dataset.date); }
    });
    document.getElementById('miniPrev').addEventListener('click', function () {
        mini.month = new Date(Date.UTC(mini.month.getUTCFullYear(), mini.month.getUTCMonth() - 1, 1));
        renderMini();
    });
    document.getElementById('miniNext').addEventListener('click', function () {
        mini.month = new Date(Date.UTC(mini.month.getUTCFullYear(), mini.month.getUTCMonth() + 1, 1));
        renderMini();
    });

    // ---------- Cuộc họp hôm nay ----------
    var todayList = document.getElementById('todayList');
    var todayHeading = document.getElementById('todayHeading');

    function loadToday() {
        var today = nowInVietnam();
        var start = ymd(today) + 'T00:00:00';
        var end = ymd(new Date(today.getTime() + 86400000)) + 'T00:00:00';
        fetchEvents(start, end)
            .then(function (events) {
                var meetings = events.filter(function (e) { return e.extendedProps.kind === 'Meeting'; })
                    .sort(function (a, b) { return a.start < b.start ? -1 : 1; });
                todayHeading.textContent = 'Cuộc họp hôm nay (' + meetings.length + ')';
                todayList.replaceChildren();
                if (meetings.length === 0) {
                    todayList.appendChild(el('li', 'ms-today-empty', 'Hôm nay bạn không có cuộc họp nào.'));
                    return;
                }
                meetings.forEach(function (e) {
                    var li = el('li', 'ms-today-item cal-tone-' + toneOf(e.extendedProps.roomName));
                    var button = el('button', 'ms-today-btn');
                    button.type = 'button';
                    var time = el('span', 'ms-today-time');
                    time.append(el('span', null, e.start.slice(11, 16)), el('span', 'ms-today-end', e.end.slice(11, 16)));
                    var body = el('span', 'ms-today-body');
                    body.append(el('span', 'ms-today-name', e.title), el('span', 'ms-today-room', e.extendedProps.roomName || 'Họp trực tuyến'));
                    button.append(time, el('span', 'ms-today-dot'), body);
                    button.addEventListener('click', function () {
                        calendar.gotoDate(ymd(today));
                        showMeeting(e.extendedProps.entityId);
                    });
                    li.appendChild(button);
                    todayList.appendChild(li);
                });
            })
            .catch(function () {
                todayList.replaceChildren(el('li', 'ms-today-empty', 'Không tải được danh sách hôm nay.'));
            });
    }

    // ---------- Bộ lọc ----------
    var filterRoom = document.getElementById('filterRoom');
    var filterStatus = document.getElementById('filterStatus');
    function applyFilters() {
        state.room = filterRoom.value;
        state.status = filterStatus.value;
        calendar.refetchEvents();
    }
    filterRoom.addEventListener('change', applyFilters);
    filterStatus.addEventListener('change', applyFilters);
    document.getElementById('filterReset').addEventListener('click', function () {
        filterRoom.value = '';
        filterStatus.value = '';
        applyFilters();
    });

    // ---------- Khung chi tiết ----------
    var detailEmpty = document.getElementById('detailEmpty');
    var detailBody = document.getElementById('detailBody');

    function icon(path) {
        var wrap = el('span', 'ms-detail-icon');
        wrap.innerHTML = '<svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" viewBox="0 0 24 24" aria-hidden="true">' + path + '</svg>';
        return wrap;
    }

    var ICONS = {
        clock: '<circle cx="12" cy="12" r="8.5" /><path d="M12 7.5V12l3 2" />',
        room: '<path d="M5 21V4.5A1.5 1.5 0 0 1 6.5 3h8A1.5 1.5 0 0 1 16 4.5V21M3 21h18M12.5 12h.01" />',
        users: '<circle cx="9" cy="8" r="3.2" /><path d="M3.5 19c.5-3 2.8-4.8 5.5-4.8s5 1.8 5.5 4.8M16 5.2a3 3 0 0 1 0 5.6M18 14.6c1.7.6 2.8 2 3.2 4.4" />',
        tool: '<rect x="3" y="4.5" width="18" height="12" rx="2" /><path d="M9 20h6M12 16.5V20" />',
        note: '<rect x="4.5" y="3.5" width="15" height="17" rx="2.5" /><path d="M8.5 9h7M8.5 13h7M8.5 17h4" />',
        pin: '<path d="M12 21s6.5-5.6 6.5-11a6.5 6.5 0 1 0-13 0C5.5 15.4 12 21 12 21z" /><circle cx="12" cy="10" r="2.3" />'
    };

    function section(iconPath, title) {
        var box = el('section', 'ms-detail-section');
        var head = el('h3', 'ms-detail-heading');
        head.append(icon(iconPath), document.createTextNode(title));
        box.appendChild(head);
        return box;
    }

    function open(contentBuilder) {
        detailBody.replaceChildren();
        contentBuilder(detailBody);
        detailEmpty.classList.add('d-none');
        detailBody.classList.remove('d-none');
        if (window.innerWidth < 1200) {
            document.getElementById('calDetail').scrollIntoView({ behavior: 'smooth', block: 'start' });
        }
    }

    function actions(links) {
        var bar = el('div', 'ms-detail-actions');
        links.forEach(function (item) {
            var link = el('a', item.className, item.text);
            link.href = item.href;
            bar.appendChild(link);
        });
        return bar;
    }

    function showTask(title, props) {
        open(function (root) {
            var head = el('div', 'ms-detail-head');
            head.append(el('span', 'ms-detail-dot is-task'), el('h3', 'ms-detail-title', title));
            root.appendChild(head);
            var list = el('dl', 'ms-detail-dl');
            (props.summary || []).forEach(function (row) {
                list.append(el('dt', null, row.label), el('dd', null, row.value));
            });
            root.appendChild(list);
            root.appendChild(actions([{ className: 'btn btn-primary', text: 'Xem công việc', href: props.link }]));
        });
    }

    function showMeeting(id) {
        detailEmpty.classList.add('d-none');
        detailBody.classList.remove('d-none');
        detailBody.replaceChildren(el('p', 'ms-detail-loading', 'Đang tải chi tiết...'));
        fetch(container.dataset.cardUrl.replace('{id}', id), { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (response) { return response.ok ? response.json() : response.json().catch(function () { return {}; }).then(function (d) { return Promise.reject(d); }); })
            .then(renderMeeting)
            .catch(function (error) {
                detailBody.replaceChildren(el('p', 'ms-detail-loading', (error && error.message) || 'Không tải được chi tiết cuộc họp.'));
            });
    }

    function renderMeeting(m) {
        open(function (root) {
            var head = el('div', 'ms-detail-head');
            head.append(el('span', 'ms-detail-dot status-' + m.status), el('h3', 'ms-detail-title', m.title));
            root.appendChild(head);
            root.appendChild(el('span', 'ms-status status-' + m.status, m.statusLabel + (m.seriesId ? ' · Họp định kỳ' : '')));

            var time = el('div', 'ms-detail-time');
            time.append(icon(ICONS.clock));
            var timeText = el('div');
            timeText.append(el('div', 'ms-detail-time-main', m.weekday + ', ' + m.when), el('div', 'ms-detail-muted', 'Thời lượng ' + m.duration));
            time.appendChild(timeText);
            root.appendChild(time);

            if (m.onlineLink && /^https?:\/\//i.test(m.onlineLink)) {
                var join = el('a', 'btn btn-primary ms-detail-join', 'Tham gia cuộc họp');
                join.href = m.onlineLink;
                join.target = '_blank';
                join.rel = 'noopener noreferrer';
                root.appendChild(join);
            }

            if (m.room) {
                var roomBox = section(ICONS.room, 'Phòng họp');
                var card = el('div', 'ms-detail-room');
                if (m.room.imageFile) {
                    var image = el('img', 'ms-detail-room-photo');
                    image.src = '/images/rooms/' + encodeURIComponent(m.room.imageFile);
                    image.alt = 'Phòng ' + m.room.name;
                    image.loading = 'lazy';
                    card.appendChild(image);
                } else {
                    card.appendChild(el('div', 'ms-detail-room-photo ms-image-slot', 'Chưa có ảnh'));
                }
                var info = el('div', 'ms-detail-room-info');
                info.appendChild(el('strong', null, m.room.name));
                if (m.room.location) {
                    var loc = el('div', 'ms-detail-muted ms-detail-line');
                    loc.append(icon(ICONS.pin), document.createTextNode(m.room.location));
                    info.appendChild(loc);
                }
                if (m.room.capacity) {
                    var cap = el('div', 'ms-detail-muted ms-detail-line');
                    cap.append(icon(ICONS.users), document.createTextNode(m.room.capacity + ' người'));
                    info.appendChild(cap);
                }
                card.appendChild(info);
                roomBox.appendChild(card);
                root.appendChild(roomBox);
            }

            var people = section(ICONS.users, 'Người tham dự (' + m.participants.length + ')');
            var avatars = el('div', 'ms-detail-people');
            m.participants.slice(0, 5).forEach(function (p) {
                var person = el('div', 'ms-person');
                var face = el('span', 'ms-person-face');
                face.appendChild(el('span', 'ms-person-initial', (p.name.trim().split(/\s+/).pop() || '?').charAt(0).toUpperCase()));
                var img = el('img');
                img.src = '/Account/Avatar/' + p.id;
                img.alt = '';
                img.onerror = function () { img.remove(); };
                face.appendChild(img);
                person.append(face, el('span', 'ms-person-name', p.name), el('span', 'ms-person-role', p.role || ' '));
                avatars.appendChild(person);
            });
            if (m.participants.length > 5) {
                var more = el('div', 'ms-person');
                more.append(el('span', 'ms-person-face ms-person-more', '+' + (m.participants.length - 5)), el('span', 'ms-person-name', ' '), el('span', 'ms-person-role', ' '));
                avatars.appendChild(more);
            }
            people.appendChild(avatars);
            root.appendChild(people);

            if (m.equipment && m.equipment.length > 0) {
                var tools = section(ICONS.tool, 'Thiết bị phòng');
                var chips = el('div', 'ms-detail-chips');
                m.equipment.forEach(function (name) { chips.appendChild(el('span', 'ms-tag', name)); });
                tools.appendChild(chips);
                root.appendChild(tools);
            }

            if (m.description) {
                var note = section(ICONS.note, 'Mô tả cuộc họp');
                note.appendChild(el('p', 'ms-detail-desc', m.description));
                root.appendChild(note);
            }

            var links = [];
            if (m.canEdit) { links.push({ className: 'btn btn-outline-secondary', text: 'Chỉnh sửa', href: m.editUrl }); }
            links.push({ className: 'btn ms-btn-info', text: 'Xem chi tiết', href: m.detailUrl });
            root.appendChild(actions(links));
        });
    }

    // ---------- Khởi động ----------
    calendar.render();
    loadToday();

    var wasNarrow = isNarrow();
    window.addEventListener('resize', function () {
        calendar.setOption('height', calendarHeight());
        if (isNarrow() !== wasNarrow) {
            wasNarrow = isNarrow();
            calendar.setOption('height', calendarHeight());
            calendar.changeView(wasNarrow ? 'listWeek' : 'timeGridWeek');
        }
    });
})();
