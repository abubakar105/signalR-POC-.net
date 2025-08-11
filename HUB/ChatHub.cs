// ChatApp.Hubs/ChatHub.cs
using chatApp.ApplicationDBContext;
using chatApp.Tables;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatApp.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly ChatAppContext _context;

        public ChatHub(ChatAppContext context)
        {
            _context = context;
        }

        // Called by client to join a chat room (1:1 or group)
        public async Task JoinRoom(Guid roomId)
        {
            var userId = Context.UserIdentifier;

            // Verify user is a member
            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId.ToString() == userId);
            if (!isMember)
                throw new HubException("Not authorized to join this room.");

            await Groups.AddToGroupAsync(Context.ConnectionId, roomId.ToString());
            await Clients.Group(roomId.ToString())
                .SendAsync("UserJoined", roomId, userId);
        }

        // Called by client to leave a chat room
        public async Task LeaveRoom(Guid roomId)
        {
            var userId = Context.UserIdentifier;
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId.ToString());
            await Clients.Group(roomId.ToString())
                .SendAsync("UserLeft", roomId, userId);
        }

        // Send a message to a room
        public async Task SendMessage(Guid roomId, string text)
        {
            var userId = Context.UserIdentifier;
            if (string.IsNullOrEmpty(userId))
                throw new HubException("User not authenticated");

            // Check if user is a member of the room
            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId.ToString() == userId);
            if (!isMember)
                throw new HubException("You are not a member of this room");

            // Persist message
            var message = new Message
            {
                Id = Guid.NewGuid(),
                ChatRoomId = roomId,
                SenderId = Guid.Parse(userId),
                Text = text,
                Timestamp = DateTime.UtcNow
            };

            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            // Broadcast to all users in the room
            await Clients.Group(roomId.ToString()).SendAsync("ReceiveMessage", roomId, new
            {
                message.Id,
                message.SenderId,
                message.Text,
                message.Timestamp
            });
        }


        // Optional: create a new group chat with members
        public async Task CreateGroup(string name, string[] memberIds)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new HubException("Group name is required");

            var creatorId = Guid.Parse(Context.UserIdentifier);

            var room = new ChatRoom
            {
                Id = Guid.NewGuid(),
                Name = name,
                IsGroup = true,
                CreatedById = creatorId,
                CreatedAt = DateTime.UtcNow
            };
            _context.ChatRooms.Add(room);

            // Add unique members (including creator)
            var allMemberIds = memberIds.Select(Guid.Parse).ToList();
            if (!allMemberIds.Contains(creatorId))
                allMemberIds.Add(creatorId);

            var members = allMemberIds.Select(id => new ChatRoomMember
            {
                ChatRoomId = room.Id,
                UserId = id,
                JoinedAt = DateTime.UtcNow
            }).ToList();

            _context.ChatRoomMembers.AddRange(members);
            await _context.SaveChangesAsync();

            // Add connected members to SignalR group and notify them
            foreach (var member in members)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, room.Id.ToString());
                await Clients.User(member.UserId.ToString()).SendAsync("GroupCreated", new
                {
                    room.Id,
                    room.Name,
                    room.IsGroup
                });
            }
        }

    }
}
