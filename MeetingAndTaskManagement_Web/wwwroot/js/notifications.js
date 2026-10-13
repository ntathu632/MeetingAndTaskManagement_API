// Chuông thông báo (FR-NTF-02): cập nhật số chưa đọc mỗi 60 giây
(function () {
    var bell = document.getElementById('notificationBell');
    if (!bell) {
        return;
    }

    var badge = document.getElementById('notificationBadge');
    var list = document.getElementById('notificationList');
    var openForm = document.getElementById('notificationOpenForm');

    function getJson(url) {
        return fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (response) {
                var type = response.headers.get('content-type') || '';
                return response.ok && type.indexOf('json') >= 0 ? response.json() : null;
            })
            .catch(function () { return null; });
    }

    function setCount(count) {
        badge.textContent = count > 99 ? '99+' : String(count);
        badge.classList.toggle('d-none', count <= 0);
    }

    function refreshCount() {
        getJson(bell.dataset.countUrl).then(function (data) {
            if (data) {
                setCount(data.count);
            }
        });
    }

    function isLocalLink(link) {
        return typeof link === 'string' && link.charAt(0) === '/' && link.charAt(1) !== '/' && link.charAt(1) !== '\\';
    }

    function renderItem(item) {
        var row = document.createElement('div');
        row.className = 'list-group-item notification-row' + (item.isRead ? '' : ' notification-unread');
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'notification-open text-start';

        var title = document.createElement('div');
        title.className = item.isRead ? '' : 'fw-semibold';
        title.textContent = item.title;
        var message = document.createElement('div');
        message.className = 'small text-truncate';
        message.textContent = item.message;
        var time = document.createElement('div');
        time.className = 'small text-muted';
        time.textContent = item.time;
        button.append(title, message, time);

        button.addEventListener('click', function () {
            openForm.elements['id'].value = item.id;
            openForm.elements['link'].value = isLocalLink(item.link) ? item.link : '';
            openForm.submit();
        });
        row.appendChild(button);
        if (!item.isRead) {
            var tick = document.createElement('button');
            tick.type = 'button';
            tick.className = 'btn btn-sm notification-read';
            tick.setAttribute('aria-label', 'Đánh dấu đã đọc: ' + item.title);
            tick.title = 'Đánh dấu đã đọc';
            var icon = document.createElement('i');
            icon.className = 'fas fa-check';
            icon.setAttribute('aria-hidden', 'true');
            tick.appendChild(icon);
            tick.addEventListener('click', function (event) {
                event.stopPropagation();
                tick.disabled = true;
                var data = new FormData();
                data.append('__RequestVerificationToken', openForm.querySelector('input[name="__RequestVerificationToken"]').value);
                fetch(bell.dataset.readUrl.replace('/0/read', '/' + item.id + '/read'), {
                    method: 'POST', body: data, credentials: 'same-origin'
                }).then(function (response) {
                    if (!response.ok || response.redirected) { throw new Error('Không đánh dấu được'); }
                    row.classList.remove('notification-unread');
                    title.classList.remove('fw-semibold');
                    tick.remove();
                    refreshCount();
                }).catch(function () {
                    tick.disabled = false;
                    tick.title = 'Chưa đánh dấu được. Bấm để thử lại.';
                    var error = row.querySelector('.notification-read-error');
                    if (!error) {
                        error = document.createElement('div');
                        error.className = 'small notification-read-error';
                        error.textContent = 'Chưa đánh dấu được. Vui lòng thử lại.';
                        button.appendChild(error);
                    }
                });
            });
            row.appendChild(tick);
        }
        return row;
    }

    function loadLatest() {
        getJson(bell.dataset.latestUrl).then(function (items) {
            list.replaceChildren();
            if (!items || items.length === 0) {
                var empty = document.createElement('div');
                empty.className = 'p-3 small text-muted';
                empty.textContent = 'Chưa có thông báo nào.';
                list.appendChild(empty);
                return;
            }
            items.forEach(function (item) { list.appendChild(renderItem(item)); });
        });
    }

    bell.addEventListener('show.bs.dropdown', loadLatest);
    refreshCount();
    setInterval(refreshCount, 60000);
})();
