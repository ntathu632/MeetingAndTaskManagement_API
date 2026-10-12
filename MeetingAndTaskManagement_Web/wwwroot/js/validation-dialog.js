// Báo lỗi nhập liệu của trình duyệt (bong bóng "Please fill out this field", "Value must be ...") bằng hộp thoại của MeetSpace.
// Mọi trang nạp tệp này: sự kiện invalid của ô nhập bị chặn bóng bóng mặc định và hiện hộp thoại với câu tiếng Việt.
(function () {
    'use strict';

    var modalElement = null;
    var modal = null;
    var pendingField = null;
    var busy = false;
    var isV5 = !!(window.bootstrap && window.bootstrap.Modal);

    function build() {
        if (modalElement) { return; }
        modalElement = document.createElement('div');
        modalElement.className = 'modal fade';
        modalElement.id = 'validationDialog';
        modalElement.tabIndex = -1;
        modalElement.setAttribute('aria-labelledby', 'validationDialogTitle');
        modalElement.setAttribute('aria-hidden', 'true');
        modalElement.innerHTML =
            '<div class="modal-dialog modal-dialog-centered"><div class="modal-content">' +
            '<div class="modal-header"><h2 class="modal-title h5" id="validationDialogTitle">Thông tin chưa hợp lệ</h2>' +
            '' + (isV5 ? '<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Đóng"></button>' : '<button type="button" class="close" data-dismiss="modal" aria-label="Đóng"><span aria-hidden="true">&times;</span></button>') + '</div>' +
            '<div class="modal-body" id="validationDialogMessage"></div>' +
            '<div class="modal-footer"><button type="button" class="btn btn-primary" ' + (isV5 ? 'data-bs-dismiss' : 'data-dismiss') + '="modal">OK</button></div>' +
            '</div></div>';
        document.body.appendChild(modalElement);
        modal = isV5 ? new bootstrap.Modal(modalElement) : { show: function () { window.jQuery(modalElement).modal('show'); } };
        var onHidden = function () {
            if (pendingField) {
                try { pendingField.focus(); } catch (e) { /* bỏ qua */ }
                pendingField = null;
            }
        };
        if (isV5) { modalElement.addEventListener('hidden.bs.modal', onHidden); } else { window.jQuery(modalElement).on('hidden.bs.modal', onHidden); }
    }

    function labelOf(field) {
        var label = field.id ? document.querySelector('label[for="' + field.id + '"]') : null;
        var text = label ? label.textContent : (field.getAttribute('aria-label') || field.name || '');
        return text.replace(/\*/g, '').replace(/\s+/g, ' ').trim();
    }

    function messageOf(field) {
        var v = field.validity;
        var name = labelOf(field);
        if (v.customError) { return field.validationMessage; }
        if (v.valueMissing) {
            var verb = field.tagName === 'SELECT' || field.type === 'checkbox' || field.type === 'radio' ? 'chọn' : 'nhập';
            return 'Vui lòng ' + verb + (name ? ' "' + name + '"' : ' thông tin này') + '.';
        }
        if (v.rangeUnderflow) { return (name ? '"' + name + '"' : 'Giá trị') + ' phải từ ' + field.min + ' trở lên.'; }
        if (v.rangeOverflow) { return (name ? '"' + name + '"' : 'Giá trị') + ' không được vượt quá ' + field.max + '.'; }
        if (v.tooShort) { return (name ? '"' + name + '"' : 'Nội dung') + ' phải có ít nhất ' + field.minLength + ' ký tự.'; }
        if (v.typeMismatch || v.patternMismatch || v.badInput) { return (name ? '"' + name + '"' : 'Giá trị') + ' không hợp lệ.'; }
        return field.validationMessage || 'Thông tin chưa hợp lệ.';
    }

    document.addEventListener('invalid', function (event) {
        event.preventDefault();
        // Chỉ báo ô lỗi đầu tiên của lần kiểm tra này
        if (busy) { return; }
        busy = true;
        setTimeout(function () { busy = false; }, 0);
        build();
        pendingField = event.target;
        document.getElementById('validationDialogMessage').textContent = messageOf(event.target);
        modal.show();
    }, true);
})();
