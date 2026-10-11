// SCR-16: bảng Kanban. Kéo thẻ sang cột khác để đổi trạng thái (FR-TSK-07), kéo trong cột để đổi thứ tự (FR-TSK-17).
// Mọi thao tác đi qua action /ajax/... của MVC, không gọi thẳng API (SRS 2.2, G2).
(function () {
    'use strict';

    var board = document.getElementById('taskBoard');
    if (!board || typeof Sortable === 'undefined') {
        return;
    }

    var token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    var message = document.getElementById('boardMessage');
    var columns = Array.prototype.slice.call(board.querySelectorAll('.task-board-cards'));
    var sortables = [];

    function showError(text) {
        message.textContent = text;
        message.classList.remove('d-none');
        message.scrollIntoView({ block: 'nearest' });
    }

    function clearError() {
        message.classList.add('d-none');
    }

    // Trong lúc chờ máy chủ thì khóa kéo thả để hai thao tác không chồng lên nhau
    function setBusy(busy) {
        sortables.forEach(function (sortable) {
            sortable.option('disabled', busy);
        });
        board.classList.toggle('task-board-busy', busy);
    }

    async function post(url, body) {
        var response = await fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
            body: JSON.stringify(body)
        });

        // Phiên đã hết hạn hoặc phải đổi mật khẩu: máy chủ chuyển hướng, tải lại trang để đi theo
        if (response.redirected) {
            window.location.reload();
            throw new Error('Phiên đăng nhập đã hết hạn');
        }

        var data = null;
        try {
            data = await response.json();
        } catch (error) {
            data = null;
        }
        if (!response.ok) {
            throw new Error(data && data.message ? data.message : 'Đã có lỗi xảy ra, vui lòng thử lại');
        }
        return data;
    }

    function applyState(card, state) {
        if (state.eTag) {
            card.dataset.etag = state.eTag;
        }
        card.dataset.allowed = state.allowedTransitions.join(',');
        card.querySelector('[data-progress]').textContent = state.progress;
        card.querySelector('[data-overdue]').classList.toggle('d-none', !state.isOverdue);
        card.querySelector('[data-review]').classList.toggle('d-none', !state.canReview);
    }

    function adjustCount(cards, delta) {
        var counter = cards.closest('.task-board-column').querySelector('[data-column-count]');
        counter.textContent = parseInt(counter.textContent, 10) + delta;
    }

    function savePosition(card) {
        var previous = card.previousElementSibling;
        return post('/ajax/tasks/' + card.dataset.taskId + '/position', {
            afterTaskId: previous ? parseInt(previous.dataset.taskId, 10) : null
        });
    }

    // Hỏi lý do bằng hộp thoại của trang; trả null khi người dùng bỏ qua
    function askReason() {
        var element = document.getElementById('reasonModal');
        var input = document.getElementById('reasonInput');
        var confirmButton = document.getElementById('reasonConfirm');
        var modal = bootstrap.Modal.getOrCreateInstance(element);

        return new Promise(function (resolve) {
            var reason = null;

            function onConfirm() {
                var value = input.value.trim();
                if (!value) {
                    input.classList.add('is-invalid');
                    return;
                }
                reason = value;
                modal.hide();
            }

            function onHidden() {
                confirmButton.removeEventListener('click', onConfirm);
                element.removeEventListener('hidden.bs.modal', onHidden);
                resolve(reason);
            }

            input.value = '';
            input.classList.remove('is-invalid');
            confirmButton.addEventListener('click', onConfirm);
            element.addEventListener('hidden.bs.modal', onHidden);
            modal.show();
        });
    }

    async function onDrop(event) {
        var card = event.item;
        var from = event.from;
        var to = event.to;
        var changedColumn = from !== to;
        if (!changedColumn && event.oldIndex === event.newIndex) {
            return;
        }

        function revert() {
            card.remove();
            from.insertBefore(card, from.children[event.oldIndex] || null);
        }

        clearError();

        var reason = null;
        if (changedColumn) {
            var target = to.dataset.status;
            if (card.dataset.allowed.split(',').indexOf(target) < 0) {
                revert();
                showError('Bạn không chuyển được công việc này sang cột "' + to.dataset.statusLabel + '".');
                return;
            }
            if (from.dataset.status === 'Done') {
                reason = await askReason();
                if (reason === null) {
                    revert();
                    return;
                }
            }
        }

        setBusy(true);
        try {
            if (changedColumn) {
                try {
                    applyState(card, await post('/ajax/tasks/' + card.dataset.taskId + '/status', {
                        status: to.dataset.status,
                        reason: reason,
                        eTag: card.dataset.etag
                    }));
                } catch (error) {
                    revert();
                    showError(error.message);
                    return;
                }
                adjustCount(from, -1);
                adjustCount(to, 1);
            }

            try {
                applyState(card, await savePosition(card));
            } catch (error) {
                // Đã đổi trạng thái thì thẻ ở lại cột mới; chỉ thứ tự là chưa lưu
                if (!changedColumn) {
                    revert();
                }
                showError(error.message);
            }
        } finally {
            setBusy(false);
        }
    }

    sortables = columns.map(function (cards) {
        return Sortable.create(cards, {
            group: 'task-board',
            draggable: '.task-card',
            animation: 150,
            // Trên màn hình cảm ứng phải nhấn giữ mới kéo, để vuốt cuộn trang vẫn dùng được
            delay: 200,
            delayOnTouchOnly: true,
            ghostClass: 'task-card-ghost',
            onEnd: onDrop
        });
    });
})();
