namespace MeetingAndTaskManagement_Contracts.Enums
{
    // SRS 7.3 bảng 4; thời gian ân hạn 30 giây chỉ áp dụng cho Rotated (BR-AUTH-03)
    public enum RefreshTokenRevokedReason
    {
        Rotated,
        Logout,
        SessionRevoked,
        ReuseDetected
    }
}
