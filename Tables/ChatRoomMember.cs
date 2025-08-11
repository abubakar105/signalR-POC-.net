namespace chatApp.Tables
{
    public class ChatRoomMember
    {
        public Guid ChatRoomId { get; set; }
        public ChatRoom ChatRoom { get; set; }

        public Guid UserId { get; set; }
        public User User { get; set; }

        public DateTime JoinedAt { get; set; }
    }

}
