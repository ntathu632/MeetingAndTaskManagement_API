namespace MeetingAndTaskManagement_Contracts.Enums
{
    // BR-MTG-13: phạm vi khi sửa hoặc hủy một buổi thuộc chuỗi họp lặp lại
    public enum SeriesScope
    {
        // Chỉ buổi được chọn (buổi trở thành ngoại lệ của chuỗi)
        This,
        // Buổi được chọn và các buổi sau nó còn ở trạng thái Đã lên lịch
        Following
    }
}
