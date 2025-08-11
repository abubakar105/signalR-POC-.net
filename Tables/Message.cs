namespace chatApp.Tables
{
    public class Message
    {
        public Guid Id { get; set; }
        public Guid ChatRoomId { get; set; }
        public ChatRoom ChatRoom { get; set; }

        public Guid SenderId { get; set; }
        public User Sender { get; set; }

        public string Text { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
