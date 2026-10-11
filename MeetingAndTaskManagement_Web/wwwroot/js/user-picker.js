// _UserPicker (SRS 9.1): chọn một hoặc nhiều người / phòng ban. Dữ liệu lấy từ /ajax/users/search và /ajax/departments.
// Cấu hình qua thuộc tính data- của phần tử .user-picker:
//   data-source="users|departments|tasks"   nguồn dữ liệu
//   data-field="ChairId"              tên trường ẩn gửi lên
//   data-multiple="true|false"        chọn nhiều hay một
//   data-required-toggle="true"       mỗi người có ô "Bắt buộc"; trường gửi lên là Field[i].UserId / IsRequired / FullName
//   data-selected='[{"id":1,"fullName":"...","isRequired":true}]'   giá trị ban đầu
(function () {
    function debounce(fn, wait) {
        var timer;
        return function () {
            var args = arguments;
            clearTimeout(timer);
            timer = setTimeout(function () { fn.apply(null, args); }, wait);
        };
    }

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) { node.className = className; }
        if (text !== undefined) { node.textContent = text; }
        return node;
    }

    function init(root) {
        var source = root.dataset.source || 'users';
        var field = root.dataset.field;
        var multiple = root.dataset.multiple === 'true';
        var requiredToggle = root.dataset.requiredToggle === 'true';
        var selected = [];
        try { selected = JSON.parse(root.dataset.selected || '[]'); } catch (e) { selected = []; }

        var input = root.querySelector('.user-picker-input');
        var results = root.querySelector('.user-picker-results');
        var chips = root.querySelector('.user-picker-chips');
        var hidden = root.querySelector('.user-picker-hidden');
        var departments = null;

        function render() {
            chips.replaceChildren();
            hidden.replaceChildren();

            selected.forEach(function (item, index) {
                var chip = el('span', 'badge bg-light text-dark border d-inline-flex align-items-center gap-2 py-2 px-2 text-wrap text-start');
                chip.appendChild(el('span', null, item.fullName));
                if (requiredToggle) {
                    var label = el('label', 'form-check-label small mb-0');
                    var box = el('input', 'form-check-input me-1');
                    box.type = 'checkbox';
                    box.checked = !!item.isRequired;
                    box.addEventListener('change', function () { item.isRequired = box.checked; render(); });
                    label.append(box, 'Bắt buộc');
                    chip.appendChild(label);
                }
                var remove = el('button', 'btn-close btn-close-sm');
                remove.type = 'button';
                remove.setAttribute('aria-label', 'Bỏ ' + item.fullName);
                remove.addEventListener('click', function () {
                    selected = selected.filter(function (s) { return s.id !== item.id; });
                    render();
                    changed();
                });
                chip.appendChild(remove);
                chips.appendChild(chip);

                if (requiredToggle) {
                    addHidden(field + '[' + index + '].UserId', item.id);
                    addHidden(field + '[' + index + '].IsRequired', item.isRequired ? 'true' : 'false');
                    addHidden(field + '[' + index + '].FullName', item.fullName);
                } else {
                    addHidden(field, item.id);
                    if (root.dataset.nameField) {
                        addHidden(root.dataset.nameField, item.fullName);
                    }
                }
            });

            if (!multiple && selected.length === 0 && root.dataset.emptyField === 'true') {
                addHidden(field, '');
            }
            if (!multiple) {
                input.classList.toggle('d-none', selected.length > 0);
            }
        }

        function addHidden(name, value) {
            var node = el('input');
            node.type = 'hidden';
            node.name = name;
            node.value = value;
            hidden.appendChild(node);
        }

        function changed() {
            root.dispatchEvent(new CustomEvent('picker:change', { bubbles: true }));
        }

        function add(item) {
            if (!multiple) {
                selected = [];
            }
            if (!selected.some(function (s) { return s.id === item.id; })) {
                selected.push({ id: item.id, fullName: item.fullName, isRequired: false });
            }
            input.value = '';
            results.replaceChildren();
            render();
            changed();
        }

        function showResults(items) {
            results.replaceChildren();
            if (items.length === 0) {
                results.appendChild(el('div', 'list-group-item small text-muted', 'Không tìm thấy kết quả'));
                return;
            }
            items.forEach(function (item) {
                var button = el('button', 'list-group-item list-group-item-action py-2 text-start');
                button.type = 'button';
                button.appendChild(el('div', null, item.fullName));
                if (item.detail) {
                    button.appendChild(el('div', 'small text-muted', item.detail));
                }
                button.addEventListener('click', function () { add(item); });
                results.appendChild(button);
            });
        }

        function get(url) {
            return fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
                .then(function (r) { return r.ok ? r.json() : []; })
                .catch(function () { return []; });
        }

        var search = debounce(function () {
            var keyword = input.value.trim();
            if (source === 'departments') {
                var apply = function (all) {
                    var lower = keyword.toLowerCase();
                    showResults(all.filter(function (d) { return !lower || d.fullName.toLowerCase().indexOf(lower) >= 0; }));
                };
                if (departments) { apply(departments); }
                else { get('/ajax/departments').then(function (all) { departments = all; apply(all); }); }
                return;
            }
            if (keyword.length < 2) {
                results.replaceChildren();
                return;
            }
            get((source === 'tasks' ? '/ajax/tasks/search?keyword=' : '/ajax/users/search?keyword=') + encodeURIComponent(keyword)).then(showResults);
        }, 250);

        input.addEventListener('input', search);
        input.addEventListener('focus', function () { if (source === 'departments') { search(); } });
        document.addEventListener('click', function (event) {
            if (!root.contains(event.target)) { results.replaceChildren(); }
        });

        render();
    }

    document.querySelectorAll('.user-picker').forEach(init);
})();
