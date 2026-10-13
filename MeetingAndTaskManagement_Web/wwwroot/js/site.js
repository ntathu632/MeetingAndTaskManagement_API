(function () {
    function removeToastLater(toast) {
        setTimeout(function () { toast.remove(); }, 2000);
    }
    document.querySelectorAll('[data-success-toast]').forEach(removeToastLater);

    var actions = new Set([
        'Publish', 'Start', 'Close', 'Reopen', 'Cancel', 'Respond',
        'AddAgendaItem', 'UpdateAgendaItem', 'ToggleAgendaItem', 'MoveAgendaItem', 'DeleteAgendaItem',
        'AddParticipants', 'RemoveParticipant', 'CreateMeetingTask', 'LinkTask', 'UnlinkTask',
        'AddMember', 'ChangeMemberRole', 'ChangeStatus', 'Archive', 'Unarchive', 'SetCompletion', 'MarkAllRead'
    ]);
    var saving = false;
    document.addEventListener('submit', async function (event) {
        var form = event.target;
        if (event.defaultPrevented || !form.closest('main') || form.method.toLowerCase() !== 'post') { return; }
        var target = new URL(form.action, location.href);
        var segments = target.pathname.split('/').filter(Boolean);
        if (target.origin !== location.origin || !['Meetings', 'Projects', 'Tasks', 'Notifications'].includes(segments[0])
            || !actions.has(segments[1])) { return; }
        event.preventDefault();
        if (saving) { return; }
        saving = true;
        var position = window.scrollY;
        var body = new FormData(form);
        if (event.submitter && event.submitter.name) { body.append(event.submitter.name, event.submitter.value); }
        var buttons = Array.from(form.querySelectorAll('button[type="submit"], input[type="submit"]')).filter(function (button) { return !button.disabled; });
        buttons.forEach(function (button) { button.disabled = true; });
        try {
            var response = await fetch(target.href, { method: 'POST', body: body, credentials: 'same-origin', headers: { 'Accept': 'text/html' } });
            if (!response.ok) { throw new Error('Không thực hiện được thao tác. Vui lòng thử lại.'); }
            var destination = new URL(response.url);
            if (destination.pathname !== location.pathname || destination.search !== location.search) {
                location.assign(destination.href);
                return;
            }
            var parsed = new DOMParser().parseFromString(await response.text(), 'text/html');
            var nextMain = parsed.querySelector('main');
            if (!nextMain) { throw new Error('Không tải được nội dung cập nhật. Vui lòng tải lại trang.'); }
            document.querySelector('main').replaceWith(document.importNode(nextMain, true));
            window.scrollTo(0, position);
            document.querySelectorAll('[data-success-toast]').forEach(function (toast) {
                document.body.appendChild(toast);
                removeToastLater(toast);
            });
            var scriptContainer = document.getElementById('pageScripts');
            scriptContainer.replaceChildren();
            var nextScripts = parsed.querySelectorAll('#pageScripts script');
            for (var source of nextScripts) {
                if (source.src && new URL(source.src).pathname.endsWith('/keep-scroll.js')) { continue; }
                var script = document.createElement('script');
                if (source.src) {
                    script.src = source.getAttribute('src');
                    await new Promise(function (resolve, reject) {
                        script.onload = resolve;
                        script.onerror = function () { reject(new Error('Không tải được chức năng của trang. Vui lòng tải lại trang.')); };
                        scriptContainer.appendChild(script);
                    });
                } else {
                    script.textContent = source.textContent;
                    scriptContainer.appendChild(script);
                }
            }
            if (window.jQuery && jQuery.validator && jQuery.validator.unobtrusive) {
                jQuery.validator.unobtrusive.parse(document.querySelector('main'));
            }
        } catch (failure) {
            var message = document.createElement('div');
            message.className = 'alert alert-danger mt-2';
            message.setAttribute('role', 'alert');
            message.textContent = failure.message;
            (form.isConnected ? form : document.querySelector('main')).appendChild(message);
        } finally {
            buttons.forEach(function (button) { button.disabled = false; });
            saving = false;
        }
    });
})();
