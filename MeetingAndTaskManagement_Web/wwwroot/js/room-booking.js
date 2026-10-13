(function () {
    var form = document.querySelector('.room-booking-form');
    if (!form) { return; }
    var count = document.getElementById('bookingParticipantCount');
    var expected = form.elements['ExpectedAttendees'];
    var capacityMessage = document.getElementById('bookingCapacityMessage');
    function updateCapacity() {
        var ids = new Set([form.dataset.organizerId]);
        form.querySelectorAll('input[name^="Participants["][name$=".UserId"]').forEach(function (input) { ids.add(input.value); });
        var room = form.elements['RoomId'];
        var capacity = Number(room.tagName === 'SELECT' ? room.selectedOptions[0].dataset.capacity : form.dataset.roomCapacity);
        var total = Math.max(ids.size, Number(expected.value) || 0);
        var exceeded = capacity > 0 && total > capacity;
        if (capacityMessage) {
            capacityMessage.textContent = exceeded ? 'Tổng số người (' + total + ') vượt sức chứa ' + capacity + ' chỗ của phòng. Hãy giảm số người hoặc đổi phòng.' : '';
            capacityMessage.classList.toggle('d-none', !exceeded);
        }
        expected.setAttribute('aria-invalid', exceeded ? 'true' : 'false');
        if (count) {
            count.textContent = 'Tổng: ' + ids.size + ' người (đã gồm người đặt) / ' + capacity + ' chỗ.' + (exceeded ? ' Phòng không đủ chỗ; hãy giảm số người hoặc đổi phòng.' : '');
            count.classList.toggle('text-danger', exceeded);
        }
        return !exceeded;
    }
    form.addEventListener('picker:change', updateCapacity);
    expected.addEventListener('input', updateCapacity);
    form.elements['RoomId'].addEventListener('change', updateCapacity);
    form.addEventListener('submit', function (event) {
        if (!updateCapacity()) { event.preventDefault(); expected.focus(); }
    });
    updateCapacity();
    var availability = document.getElementById('bookingAvailability');
    var roomBusy = false;
    var checkVersion = 0;
    var checkTimer;
    function checkAvailability() {
        if (!availability || !form.dataset.availabilityUrl) { return; }
        var version = ++checkVersion;
        roomBusy = false;
        clearTimeout(checkTimer);
        availability.textContent = 'Đang kiểm tra phòng…';
        checkTimer = setTimeout(function () {
            var query = new URLSearchParams({ roomId: form.elements['RoomId'].value, start: form.querySelector('[name="StartLocal"]').value, end: form.querySelector('[name="EndLocal"]').value });
            fetch(form.dataset.availabilityUrl + '?' + query, { credentials: 'same-origin' })
                .then(function (response) { return response.json().then(function (data) { if (!response.ok) { throw new Error(data.message || 'Không kiểm tra được phòng.'); } return data; }); })
                .then(function (data) {
                    if (version !== checkVersion) { return; }
                    roomBusy = !data.available;
                    availability.textContent = roomBusy ? 'Phòng đã có lịch trong khoảng giờ này. Chọn giờ khác hoặc đổi phòng.' : 'Phòng còn trống trong khoảng giờ đã chọn.';
                    availability.classList.toggle('text-danger', roomBusy);
                })
                .catch(function (error) { if (version === checkVersion) { availability.textContent = error.message; availability.classList.add('text-danger'); } });
        }, 250);
    }
    ['RoomId', 'StartLocal', 'EndLocal'].forEach(function (name) { form.querySelector('[name="' + name + '"]').addEventListener('change', checkAvailability); });
    form.addEventListener('submit', function (event) { if (roomBusy) { event.preventDefault(); availability.scrollIntoView({ block: 'center' }); } });
    checkAvailability();
    document.querySelectorAll('[data-booking-room]').forEach(function (button) {
        button.addEventListener('click', function () {
            button.form.elements['RoomId'].value = button.dataset.bookingRoom;
            var heading = document.getElementById('selectedBookingRoom');
            var info = document.getElementById('selectedBookingRoomInfo');
            if (heading) { heading.textContent = button.dataset.roomName; }
            if (info) { info.textContent = button.dataset.roomCapacity + ' chỗ'; }
            document.querySelectorAll('[data-booking-room]').forEach(function (item) {
                item.setAttribute('aria-pressed', item === button ? 'true' : 'false');
            });
            var equipment = document.querySelector('.room-booking-equipment');
            if (equipment) { equipment.replaceChildren(); }
            form.dataset.roomCapacity = button.dataset.roomCapacity;
            updateCapacity();
            checkAvailability();
        });
    });
})();
