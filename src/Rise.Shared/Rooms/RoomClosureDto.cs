namespace Rise.Shared.Rooms;

public static class RoomClosureDto
{
    public class Index
    {
        public required int Id { get; set; }
        public required int RoomId { get; set; }
        public required string RoomName { get; set; }
        public required DateOnly From { get; set; }
        public required DateOnly To { get; set; }
        public string? Reason { get; set; }
        public required bool IsActive { get; set; }
    }
}
