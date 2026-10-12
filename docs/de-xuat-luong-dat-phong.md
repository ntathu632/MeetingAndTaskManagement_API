# Đề xuất sửa SRS: luồng đặt phòng họp

Ngày: 13/10/2026. Người dùng đã chấp nhận luồng đề xuất trong cuộc trò chuyện. Đã triển khai phiên bản đặt phòng nhanh theo mục 3–5, dùng chung lịch giữ phòng và cơ chế khóa với cuộc họp. Tài liệu này ghi nhận phần bổ sung đã được chấp nhận; SRS gốc vẫn cần cập nhật các mục liệt kê ở phần 6.

## 1. Những gì SRS hiện quy định

- Mục 1.2: phòng là một trường của cuộc họp, tối đa một phòng; tự chấp nhận khi không trùng, không có quy trình duyệt phòng.
- FR-ROOM-04: tìm phòng trống theo thời gian, số người, thiết bị; phòng đang hoạt động, đủ sức chứa, đủ thiết bị; sắp xếp sức chứa tăng dần, phân trang.
- UC-07 mới được liệt kê dưới dạng tóm tắt: xem lịch phòng và tìm phòng trống, chưa đặc tả đầy đủ bước xác nhận đặt.
- UC-08, mục 5.3: nhập thông tin cuộc họp, chọn phòng trống rồi gửi lời mời; thành công chuyển đến chi tiết cuộc họp.
- BR-MTG-01/02: giới hạn thời gian, không trùng phòng; kiểm tra và ghi trong cùng transaction, kể cả hai yêu cầu đồng thời. Nháp không giữ phòng.
- BR-MTG-07: người tổ chức/chủ trì/thư ký tự động tham gia; chủ trì mặc định là người tổ chức. Không quy định phải mời thêm một người khác.
- SCR-08 là form cuộc họp; SCR-11 là danh sách phòng, lịch phòng và tìm phòng trống.

Như vậy, SRS chưa định nghĩa đặt phòng độc lập với cuộc họp. Đây là khoảng thiếu trong đặc tả trải nghiệm, không đủ cơ sở kết luận toàn bộ mô hình hiện tại sai.

## 2. Điểm chưa khớp trong ứng dụng

- `_MainNavItems.cshtml`: mục Đặt phòng trỏ thẳng tới Meetings/Create, bỏ qua tìm phòng trống.
- Rooms/Available đã tìm phòng theo thời gian, số người và thiết bị, nhưng Đặt phòng này lại mở form tạo cuộc họp đầy đủ.
- Form cuộc họp hiện lấy danh sách phòng để chọn; bước kiểm tra sau đó mới báo trùng. Cần đối chiếu lại yêu cầu UC-08 chọn từ danh sách phòng trống.
- Tên nút Gửi lời mời khiến người chỉ cần giữ phòng khó biết thao tác nào thực sự hoàn tất việc đặt.

## 3. Luồng đề xuất

Cập nhật theo quyết định tiếp theo của người dùng: gộp Tìm phòng và Đặt phòng vào một trang Phòng họp; bỏ mục Đặt phòng riêng trên thanh điều hướng. Trang có hai tab Tìm phòng và Lượt đặt của tôi. Chưa chọn giờ thì xem danh sách phòng; đã chọn giờ thì tìm phòng phù hợp còn trống. Chọn phòng mở form bên cạnh danh sách, giữ phòng/thời gian/bộ lọc; trên điện thoại form xếp dọc. Form kiểm tra tình trạng phòng khi đổi giờ và vẫn kiểm tra lại khi xác nhận. Các bước dưới đây là các thao tác trong cùng luồng, không yêu cầu chuyển trang tìm kiếm rồi chọn lại phòng.

Đặt phòng → Chọn thời gian và nhu cầu → Tìm phòng trống → Chọn phòng → Xác nhận đặt → Xem lượt đặt.

1. Người dùng mở Đặt phòng. Nhập bắt đầu, kết thúc; số người và thiết bị là bộ lọc tùy chọn. Hiển thị ngày/tháng/năm, giờ 24 tiếng, giờ Việt Nam.
2. Bấm Tìm phòng trống. Chỉ trả phòng trống trong toàn bộ khoảng thời gian, đáp ứng bộ lọc. Thẻ phòng có tên, vị trí, sức chứa, thiết bị và nút Chọn phòng.
3. Chọn phòng mở phần xác nhận gọn: phòng và thời gian đã chọn, tên/mục đích sử dụng bắt buộc, ghi chú tùy chọn. Người đặt lấy từ tài khoản đăng nhập. Có Đổi phòng và Đổi thời gian.
4. Phần Mời người tham gia là tùy chọn, mặc định đóng. Không yêu cầu chủ trì, thư ký, agenda, dự án hay link cho thao tác đặt phòng thông thường.
5. Bấm Xác nhận đặt phòng. Máy chủ kiểm tra lại thời gian, phòng hoạt động và xung đột trong cùng transaction; chỉ giữ phòng khi ghi thành công.
6. Thành công: thông báo Đặt phòng thành công, hiện mã lượt đặt, phòng, thời gian, người đặt; cho xem lịch, sửa hoặc hủy theo quyền và trạng thái.

Luồng khác: Phòng họp → Xem phòng → Chọn thời gian → kiểm tra phòng đó → cùng bước xác nhận. Tạo cuộc họp riêng vẫn hỗ trợ trực tuyến/kết hợp, mời người, agenda, biên bản.

## 4. Quy tắc và ngoại lệ cần ghi rõ

- Tìm kiếm/chọn phòng không giữ chỗ; không hứa phòng còn trống đến lúc xác nhận.
- Người khác vừa đặt: từ chối toàn bộ lượt đặt, giữ thông tin đã nhập, hiện phòng thay thế; không tự chuyển sang phòng khác.
- Đổi thời gian phải làm mới kết quả; lựa chọn phòng cũ phải được kiểm tra lại.
- Không có phòng phù hợp: gợi ý đổi giờ hoặc giảm bộ lọc; không tự đặt phòng thiếu yêu cầu.
- Áp dụng giới hạn hiện có: kết thúc sau bắt đầu, tối đa 24 giờ, không bắt đầu trong quá khứ, giới hạn đặt trước 180 ngày. Không thêm quy trình duyệt.
- Hai lượt nối tiếp được phép, ví dụ một lượt kết thúc 09:00 và lượt sau bắt đầu 09:00.
- Không chọn thêm người vẫn đặt được. Nếu chỉ đặt phòng, không gửi lời mời đến người không được chọn.
- Nếu nhập số người dự kiến, lưu con số này để xác nhận sức chứa; không suy ra từ danh sách người được mời. Ví dụ đặt cho 10 người nhưng chưa mời ai vẫn phải tìm phòng ít nhất 10 chỗ.
- Khi sửa, việc giữ phòng mới và giải phóng phòng cũ phải nguyên tử; sửa thất bại giữ lượt đặt cũ. Hủy thành công giải phóng khoảng giờ.
- Không có Lưu nháp trong luồng đặt phòng nhanh ở phiên bản đầu; nháp cuộc họp vẫn không giữ phòng. Lặp lại vẫn nằm trong luồng cuộc họp hiện tại cho đến khi đặc tả riêng được bổ sung.

## 5. Dữ liệu và vòng đời

Ưu tiên phiên bản đầu: dùng chung nguồn lịch giữ phòng và cơ chế khóa phòng hiện có, bổ sung cách nhận biết bản ghi được tạo từ đặt phòng nhanh. Không tạo một bảng lịch riêng mà kiểm tra xung đột tách biệt với Meetings.

Đây vẫn là thay đổi nghiệp vụ, không chỉ đổi chữ trên nút: cần quy định lượt đặt nhanh hiển thị ở đâu, thông báo nào được phát sinh, ai được sửa/hủy, có đi vào báo cáo cuộc họp hay không. Đề xuất người đặt và Admin được sửa/hủy; trong giao diện lịch phân biệt Lượt đặt phòng với Cuộc họp. Lượt đặt nhanh không tự xuất hiện như lời mời hoặc cuộc họp cần điểm danh/biên bản. Nếu dùng chung Meetings, phải điều chỉnh các chức năng đọc dữ liệu và vòng đời cho đúng phân loại đó.

Không ép người chỉ đặt phòng bấm Bắt đầu/Kết thúc cuộc họp. Với lượt đặt, hiển thị Sắp tới/Đang trong giờ đặt/Đã qua theo thời gian và Đã hủy theo thao tác hủy; đây là trạng thái hiển thị riêng, không tự đổi Meeting.Status trái SRS. Sau giờ kết thúc, khoảng giờ cũ không chặn các lượt tương lai theo công thức giao nhau.

Chỉ cân nhắc thực thể RoomBooking độc lập khi có nhu cầu giữ phòng không liên quan cuộc họp, duyệt đặt hoặc báo cáo tài nguyên riêng. Khi đó phải đặc tả quan hệ booking–meeting và kiểm tra xung đột thống nhất giữa cả hai loại.

## 6. Các mục SRS cần sửa

Giữ mã cũ; cấp mã mới cho yêu cầu mới, theo quy ước của SRS.

| Mục | Đề xuất sửa |
| --- | --- |
| 1.2 và 1.3 | Làm rõ đặt phòng nhanh và tạo cuộc họp; định nghĩa lượt đặt, người đặt, người dự kiến sử dụng, quan hệ với cuộc họp. |
| FR-ROOM-04 | Nâng từ Should lên Must nếu Đặt phòng là chức năng chính; bổ sung thay thời gian làm mới kết quả. |
| FR-ROOM mới | Xác nhận đặt, xem lượt đặt của tôi, sửa/dời/hủy; quyền, thông báo, dữ liệu cần lưu, kiểm tra đồng thời. |
| UC-07 và UC mới | Đặc tả tìm phòng, chọn phòng, xác nhận, thành công và ngoại lệ; UC-07 chỉ tìm kiếm không đồng nghĩa đã đặt. |
| UC-08 | Người tham dự bổ sung và agenda đều tùy chọn; chọn phòng trống theo thời gian; chỉ gửi lời mời cho người thực sự được mời. |
| BR-MTG và BR-ROOM | Xác định quy tắc dùng chung cho thời gian/trùng phòng; số người dự kiến; quyền sửa/hủy và vòng đời lượt đặt. |
| SCR-08/SCR-11 và màn hình mới | Đặt phòng mở tìm phòng trống; xác nhận gọn; Tạo cuộc họp mở form riêng. |
| Mục 3, 7, 8, 10 và ma trận truy vết | Cập nhật quyền, mô hình dữ liệu, API, kiểm thử và liên kết FR/UC/BR/màn hình tương ứng. |

## 7. Tiêu chí nghiệm thu tối thiểu

1. Đặt phòng không mở form tạo cuộc họp ngay.
2. Có thể hoàn tất đặt chỉ với thời gian, phòng và mục đích, không mời thêm người.
3. Bộ lọc trả phòng đủ sức chứa/thiết bị và trống toàn bộ khoảng giờ.
4. Hai người cùng xác nhận một phòng, cùng giờ: chỉ một lượt thành công.
5. Lưu nháp cuộc họp không làm mất phòng khỏi kết quả; hủy lượt đặt giải phóng khoảng giờ.
6. Sửa thất bại không làm mất lượt đặt cũ; lịch và danh sách của tôi phản ánh kết quả thành công.
7. Một lượt đặt không tạo thêm một lịch giữ phòng thứ hai khi bổ sung thông tin cuộc họp.
8. Đặt nhanh không gửi thông báo mời họp khi không có người được mời, và không ép xử lý biên bản/điểm danh.

Ưu tiên thực hiện: sửa điểm vào và tìm phòng trước; xây xác nhận gọn và hành vi lưu; sau đó thống nhất danh sách, lịch, quyền sửa/hủy và báo cáo. Không chỉ đổi Đặt phòng thành Tạo cuộc họp rồi coi như đã giải quyết.
