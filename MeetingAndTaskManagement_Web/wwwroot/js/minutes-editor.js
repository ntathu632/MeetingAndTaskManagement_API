// Trình soạn biên bản (SCR-10): TinyMCE tự host, chỉ các định dạng mà API giữ lại (BR-MIN-04)
(function () {
    var form = document.getElementById('minutesForm');
    if (!form || typeof tinymce === 'undefined') {
        return;
    }

    var contentField = document.getElementById('minutesContent');
    var savedContent = contentField.value;
    tinymce.init({
        selector: '#minutesContent',
        license_key: 'gpl',
        language: 'vi',
        language_url: '/lib/tinymce/langs/vi.js',
        plugins: 'lists link table',
        toolbar: 'undo redo | blocks | bold italic underline strikethrough | bullist numlist | blockquote link table | removeformat',
        toolbar_mode: 'wrap',
        block_formats: 'Đoạn văn=p; Tiêu đề lớn=h3; Tiêu đề nhỏ=h4',
        menubar: false,
        branding: false,
        promotion: false,
        height: 420,
        resize: true,
        convert_urls: false,
        relative_urls: false,
        link_default_protocol: 'https',
        target_list: false,
        link_title: false,
        valid_elements: 'p,br,strong/b,em/i,u,s/strike,ul,ol,li,h3,h4,blockquote,a[href],table,thead,tbody,tr,th,td',
        paste_data_images: false,
        setup: function (editor) {
            editor.on('init', function () { editor.setContent(savedContent); });
        }
    });

    // Đảm bảo nội dung trình soạn được ghi vào textarea trước khi gửi
    form.addEventListener('submit', function () {
        tinymce.triggerSave();
    });
})();
