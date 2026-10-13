// Giữ vị trí cuộn của trang sau khi gửi một biểu mẫu POST rồi trang tải lại (thêm thành viên, thêm công việc, điểm danh...),
// để trang không nhảy lên đầu. Chỉ khôi phục nếu quay lại đúng trang đó trong vòng 15 giây.
(function () {
    var key = 'ms-scroll:' + window.location.pathname;
    try {
        var saved = sessionStorage.getItem(key);
        if (saved) {
            sessionStorage.removeItem(key);
            var data = JSON.parse(saved);
            if (data && Date.now() - data.t < 15000) {
                window.requestAnimationFrame(function () { window.scrollTo(0, data.y); });
            }
        }
    } catch (e) { }

    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (event.defaultPrevented || !form || String(form.method).toLowerCase() !== 'post') { return; }
        try { sessionStorage.setItem(key, JSON.stringify({ y: window.scrollY, t: Date.now() })); } catch (e) { }
    });
})();
