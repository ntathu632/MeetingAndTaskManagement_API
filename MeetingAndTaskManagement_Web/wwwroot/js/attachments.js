// Báo sớm khi tệp vượt dung lượng cho phép, trước khi gửi lên máy chủ (BR-FILE-01)
(function () {
    document.querySelectorAll('form[data-attachment-form]').forEach(function (form) {
        var maxBytes = Number(form.dataset.maxBytes);
        var input = form.querySelector('input[type="file"]');
        if (!input || !maxBytes) {
            return;
        }

        input.addEventListener('change', function () {
            var file = input.files && input.files[0];
            if (file && file.size > maxBytes) {
                input.value = '';
                input.setCustomValidity('Tệp vượt quá dung lượng tối đa ' + Math.round(maxBytes / (1024 * 1024)) + ' MB');
                input.reportValidity();
            } else {
                input.setCustomValidity('');
            }
        });
    });
})();
