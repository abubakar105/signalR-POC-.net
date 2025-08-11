namespace chatApp.Tables
{
    public class User
    {
        public Guid Id { get; set; }
        public string UserName { get; set; }
        public string PasswordHash { get; set; }
        public string DisplayName { get; set; }
        public DateTime LastSeen { get; set; }

        // initialized collections
        public ICollection<ChatRoomMember> ChatRoomMembers { get; set; } = new List<ChatRoomMember>();
        public ICollection<Contact> Contacts { get; set; } = new List<Contact>();
        public ICollection<Message> MessagesSent { get; set; } = new List<Message>();
    }

}
