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
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'list-group-item list-group-item-action text-start' + (item.isRead ? '' : ' notification-unread');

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
        return button;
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
