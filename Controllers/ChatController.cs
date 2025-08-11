using chatApp.ApplicationDBContext;
using chatApp.Tables;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace chatApp.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly ChatAppContext _context;

        public ChatController(ChatAppContext context)
        {
            _context = context;
        }

        [HttpGet("{roomId}/messages")]
        public async Task<IActionResult> GetMessages(Guid roomId, int skip = 0, int take = 50)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);

            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId == userId);

            if (!isMember) return Forbid();

            var messages = await _context.Messages
                .Where(m => m.ChatRoomId == roomId)
                .OrderByDescending(m => m.Timestamp)
                .Skip(skip)
                .Take(take)
                .Select(m => new { m.Id, m.SenderId, m.Text, m.Timestamp })
                .ToListAsync();

            return Ok(messages.OrderBy(m => m.Timestamp));
        }

        [HttpGet("rooms/{roomId}")]
        public async Task<IActionResult> GetRooms(Guid roomId)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId == userId);

            if (!isMember) return Forbid();

            var rooms = await _context.ChatRoomMembers
                .Where(m => m.UserId == userId)
                .Select(m => new ChatRoomDto
                {
                    Id = m.ChatRoom.Id,
                    Name = m.ChatRoom.Name,
                    IsGroup = m.ChatRoom.IsGroup,
                    LastMessage = m.ChatRoom.Messages
                        .OrderByDescending(msg => msg.Timestamp)
                        .Select(msg => msg.Text)
                        .FirstOrDefault(),
                    LastMessageTime = m.ChatRoom.Messages
                        .OrderByDescending(msg => msg.Timestamp)
                        .Select(msg => (DateTime?)msg.Timestamp)
                        .FirstOrDefault(),
                    Members = m.ChatRoom.Members.Select(mem => new ChatRoomMemberDto
                    {
                        UserId = mem.UserId,
                        DisplayName = mem.User.DisplayName,
                        //ProfilePictureUrl = mem.User.ProfilePictureUrl
                    }).ToList()
                })
                .ToListAsync();

            return Ok(rooms);
        }
    }

    public class ChatRoomDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool IsGroup { get; set; }
        public string LastMessage { get; set; }
        public DateTime? LastMessageTime { get; set; }
        public List<ChatRoomMemberDto> Members { get; set; } = new();
    }

    public class ChatRoomMemberDto
    {
        public Guid UserId { get; set; }
        public string DisplayName { get; set; }
        public string ProfilePictureUrl { get; set; }
    }
}
