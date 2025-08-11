namespace chatApp.Tables
{
    public class Contact
    {
        public Guid UserId { get; set; }
        public User User { get; set; }

        public Guid FriendId { get; set; }
        public User Friend { get; set; }

        public ContactStatus Status { get; set; }
        public DateTime RequestedAt { get; set; }
    }
}
