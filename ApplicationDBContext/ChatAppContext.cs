using chatApp.Tables;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace chatApp.ApplicationDBContext
{
    public class ChatAppContext : DbContext
    {
        public ChatAppContext(DbContextOptions<ChatAppContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Contact> Contacts { get; set; }
        public DbSet<ChatRoom> ChatRooms { get; set; }
        public DbSet<ChatRoomMember> ChatRoomMembers { get; set; }
        public DbSet<Message> Messages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Contact: composite key (already correct)
            modelBuilder.Entity<Contact>()
                .HasKey(c => new { c.UserId, c.FriendId });

            modelBuilder.Entity<Contact>()
                .HasOne(c => c.User)
                .WithMany(u => u.Contacts)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Contact>()
                .HasOne(c => c.Friend)
                .WithMany()
                .HasForeignKey(c => c.FriendId)
                .OnDelete(DeleteBehavior.Restrict);

            // ChatRoomMember: COMPOSITE KEY (ChatRoomId + UserId)
            modelBuilder.Entity<ChatRoomMember>()
                .HasKey(m => new { m.ChatRoomId, m.UserId });

            modelBuilder.Entity<ChatRoomMember>()
                .HasOne(m => m.ChatRoom)
                .WithMany(r => r.Members)
                .HasForeignKey(m => m.ChatRoomId)
                .OnDelete(DeleteBehavior.Cascade);

            // Make sure User has nav property for room-members if you want. If not, WithMany() is fine:
            modelBuilder.Entity<ChatRoomMember>()
                .HasOne(m => m.User)
                .WithMany(u => u.ChatRoomMembers) // ensure User has ICollection<ChatRoomMember> ChatRoomMembers {get;set;}
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ChatRoom.CreatedBy relationship
            modelBuilder.Entity<ChatRoom>()
                .HasOne(r => r.CreatedBy)
                .WithMany()
                .HasForeignKey(r => r.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // Default values
            modelBuilder.Entity<ChatRoom>()
                .Property(r => r.IsGroup)
                .HasDefaultValue(false);

            // Use UTC default for timestamp (SQL Server)
            modelBuilder.Entity<Message>()
                .Property(m => m.Timestamp)
                .HasDefaultValueSql("GETUTCDATE()");
        }

    }
}
