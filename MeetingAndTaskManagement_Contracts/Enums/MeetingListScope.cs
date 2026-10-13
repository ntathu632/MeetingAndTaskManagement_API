namespace MeetingAndTaskManagement_Contracts.Enums
{
    // GET /meetings?scope= (FR-MTG-10)
    public enum MeetingListScope
    {
        // Đã lên lịch hoặc đang họp, tôi có liên quan (tổ chức, chủ trì, thư ký hoặc được mời)
        Upcoming,
        // Đã kết thúc hoặc đã hủy, tôi có liên quan
        Past,
        // Tôi là người tổ chức (không gồm Nháp)
        Organized,
        // Tôi được mời, không phải người tổ chức (không gồm Nháp)
        Invited,
        // Nháp tôi là người tổ chức, chủ trì hoặc thư ký
        Drafts,
        // Mọi cuộc họp, chỉ Admin
        All,
        Accepted,
        Declined
    }
}
