using chatApp.ApplicationDBContext;
using chatApp.Tables;
using ChatApp.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace chatApp.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]

    public class ContactsController : ControllerBase
    {
        private readonly ChatAppContext _context;
        private readonly IHubContext<ChatHub> _hubContext;

        public ContactsController(ChatAppContext context, IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _hubContext = hubContext;
        }


        [HttpGet("{roomId}/messages")]
        public async Task<IActionResult> GetMessages(Guid roomId, int skip = 0, int take = 50)
        {
            var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value!);

            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId == userId);
            if (!isMember)
                return Forbid();

            var messages = await _context.Messages
                .Where(m => m.ChatRoomId == roomId)
                .OrderByDescending(m => m.Timestamp)
                .Skip(skip)
                .Take(take)
                .Select(m => new {
                    m.Id,
                    m.SenderId,
                    m.Text,
                    m.Timestamp
                })
                .ToListAsync();

            return Ok(messages.OrderBy(m => m.Timestamp));
        }
        //[HttpGet]
        //public async Task<IActionResult> GetAllUsersForOpenChat()
        //{
        //    var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        //    if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

        //    var currentUserId = Guid.Parse(userIdClaim);

        //    var users = await _context.Users
        //        .AsNoTracking()
        //        .Where(u => u.Id != currentUserId)                  // exclude current user
        //        .Select(u => new ContactDto
        //        {
        //            Id = u.Id,
        //            UserName = u.UserName,
        //            DisplayName = u.DisplayName,
        //            // AvatarUrl = u.AvatarUrl   // uncomment if User has this property
        //        })
        //        .OrderBy(u => u.DisplayName)
        //        .ToListAsync();

        //    return Ok(users);
        //}
        [HttpGet]
        public async Task<IActionResult> GetAllUsersForOpenChat()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

            var currentUserId = Guid.Parse(userIdClaim);

            // Get all individual users except the current one
            var users = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id != currentUserId)
                .Select(u => new
                {
                    Id = u.Id,
                    Name = u.DisplayName,
                    UserName = u.UserName,
                    IsGroup = false
                })
                .ToListAsync();

            // Get all groups where the current user is a member
            var groups = await _context.ChatRoomMembers
                .Where(m => m.UserId == currentUserId && m.ChatRoom.IsGroup)
                .Select(m => new
                {
                    Id = m.ChatRoom.Id,
                    Name = m.ChatRoom.Name,
                    UserName = (string)null, // not applicable
                    IsGroup = true
                })
                .ToListAsync();

            // Combine into one list
            var combined = users.Concat(groups).OrderBy(x => x.Name).ToList();

            return Ok(combined);
        }


        //[HttpGet]
        //public async Task<IActionResult> GetContacts()
        //{
        //    var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value!);

        //    var contacts = await _context.Contacts
        //        .Include(c => c.Friend)
        //        //.Where(c => c.UserId == userId && c.Status == ContactStatus.Accepted)
        //        .Where(c => c.UserId == userId)
        //        .Select(c => new
        //        {
        //            c.Friend.Id,
        //            c.Friend.UserName,
        //            c.Friend.DisplayName
        //        })
        //        .ToListAsync();

        //    return Ok(contacts);
        //}


        [HttpPost("request")]
        public async Task<IActionResult> SendRequest([FromBody] FriendRequestDto dto)
        {
            var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value!);
            var targetId = dto.FriendId;

            if (userId == targetId)
                return BadRequest("Cannot add yourself.");

            var exists = await _context.Contacts.AnyAsync(c => c.UserId == userId && c.FriendId == targetId);
            if (exists)
                return BadRequest("Request already exists or you are already friends.");

            var request = new Contact
            {
                UserId = userId,
                FriendId = targetId,
                Status = ContactStatus.Pending,
                RequestedAt = DateTime.UtcNow
            };

            _context.Contacts.Add(request);
            await _context.SaveChangesAsync();

            return Ok();
        }


        [HttpPost("accept")]
        public async Task<IActionResult> AcceptRequest([FromBody] FriendRequestDto dto)
        {
            var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value!);
            var requesterId = dto.FriendId;

            var request = await _context.Contacts
                .FirstOrDefaultAsync(c => c.UserId == requesterId && c.FriendId == userId && c.Status == ContactStatus.Pending);
            if (request == null)
                return NotFound("Friend request not found.");

            request.Status = ContactStatus.Accepted;
            _context.Contacts.Update(request);

            var reciprocal = new Contact
            {
                UserId = userId,
                FriendId = requesterId,
                Status = ContactStatus.Accepted,
                RequestedAt = DateTime.UtcNow
            };
            _context.Contacts.Add(reciprocal);

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPost("createGroup")]
        public async Task<IActionResult> CreateGroup([FromBody] CreateGroupDto dto)
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();
            var creatorId = Guid.Parse(userIdClaim);

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Group name required.");

            // Validate members exist
            var uniqueMembers = dto.MemberIds.Distinct().ToList();
            if (!uniqueMembers.Contains(creatorId)) uniqueMembers.Add(creatorId);

            var missing = await _context.Users
                .Where(u => uniqueMembers.Contains(u.Id))
                .Select(u => u.Id)
                .ToListAsync();

            if (missing.Count != uniqueMembers.Count)
                return BadRequest("One or more member IDs are invalid.");

            // Create group room
            var room = new ChatRoom
            {
                Id = Guid.NewGuid(),
                Name = dto.Name,
                IsGroup = true,
                CreatedById = creatorId,
                CreatedAt = DateTime.UtcNow
            };

            _context.ChatRooms.Add(room);
            await _context.SaveChangesAsync(); // persist room to get it in DB / avoid tracking issues

            // Add members
            var members = uniqueMembers.Select(id => new ChatRoomMember
            {
                ChatRoomId = room.Id,
                UserId = id,
                JoinedAt = DateTime.UtcNow
            }).ToList();

            _context.ChatRoomMembers.AddRange(members);
            await _context.SaveChangesAsync();

            // Notify members via SignalR that a group was created (if they're connected)
            // Send to each user by userId
            var userIdsAsString = uniqueMembers.Select(g => g.ToString()).ToArray();
            await _hubContext.Clients.Users(userIdsAsString).SendAsync("GroupCreated", new
            {
                room.Id,
                room.Name,
                room.IsGroup,
                Participants = uniqueMembers
            });

            return Ok(new { roomId = room.Id });
        }

        public class CreateGroupDto
        {
            public string Name { get; set; } = string.Empty;
            public List<Guid> MemberIds { get; set; } = new();
        }


        [HttpPost]
        public async Task<IActionResult> AddContact([FromBody] CreateContactDto dto)
        {
            if (dto.UserId == dto.FriendId)
            {
                return BadRequest("You cannot add yourself as a contact.");
            }

            // Check if already exists
            bool exists = await _context.Contacts
                .AnyAsync(c =>
                    (c.UserId == dto.UserId && c.FriendId == dto.FriendId) ||
                    (c.UserId == dto.FriendId && c.FriendId == dto.UserId));

            if (exists)
            {
                return Conflict("Contact request already exists.");
            }

            var contact = new Contact
            {
                UserId = dto.UserId,
                FriendId = dto.FriendId,
                Status = ContactStatus.Pending,
                RequestedAt = DateTime.UtcNow
            };

            _context.Contacts.Add(contact);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Contact request sent." });
        }

        public class AddContactDto
        {
            public Guid UserId { get; set; }
            public Guid FriendId { get; set; }
        }
        // Create room (generates GUID server-side)
        [HttpPost("addRoom")]
        public async Task<IActionResult> CreateRoom([FromBody] CreateChatRoomDto dto)
        {
            var newRoom = new ChatRoom
            {
                Id = Guid.NewGuid(),
                Name = dto.Name,
                IsGroup = dto.IsGroup,
                CreatedAt = DateTime.UtcNow,
                CreatedById = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier).Value)
            };

            _context.ChatRooms.Add(newRoom);
            await _context.SaveChangesAsync();

            return Ok(new { roomId = newRoom.Id });
        }

        [HttpGet("my-rooms")]
        public async Task<IActionResult> GetMyChatRooms()
        {
            // 1️⃣ Get the logged-in user's Guid from JWT claims
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            // 2️⃣ Query to get all chat rooms where this user is a member
            var rooms = await _context.ChatRoomMembers
                .Where(m => m.UserId == userId)
                .Select(m => new
                {
                    m.ChatRoom.Id,
                    m.ChatRoom.Name,
                    m.ChatRoom.IsGroup,
                    LastMessage = m.ChatRoom.Messages
                        .OrderByDescending(msg => msg.Timestamp)
                        .Select(msg => new { msg.Text, msg.Timestamp })
                        .FirstOrDefault(),
                    Participants = m.ChatRoom.Members.Select(mem => new
                    {
                        mem.UserId,
                        mem.User.DisplayName,
                        mem.User.UserName
                    })
                })
                .ToListAsync();

            return Ok(rooms);
        }

        // Add members to an existing room
        [HttpPost("{roomId:guid}/members")]
        public async Task<IActionResult> AddMembers(Guid roomId, [FromBody] List<Guid> userIds)
        {
            var members = userIds.Select(userId => new ChatRoomMember
            {
                ChatRoomId = roomId,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            }).ToList();

            _context.ChatRoomMembers.AddRange(members);
            await _context.SaveChangesAsync();

            return Ok();
        }


        // Get or create one-to-one room (safe pattern)
        // ContactsController.cs (replace your current oneToOne endpoint)
        [HttpPost("oneToOne/{friendId}")]
        public async Task<IActionResult> GetOrCreateOneToOneRoom(Guid friendId)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();
            var userId = Guid.Parse(userIdClaim);
            if (userId == friendId) return BadRequest("Cannot create one-to-one room with yourself.");

            // 1) Ensure both users exist
            if (!await _context.Users.AnyAsync(u => u.Id == friendId))
                return NotFound("Friend not found.");

            // 2) Try to find an existing one-to-one room (no tracking)
            var existingRoomId = await _context.ChatRoomMembers
                .AsNoTracking()
                .Where(m => m.UserId == userId || m.UserId == friendId)
                .GroupBy(m => m.ChatRoomId)
                .Where(g => g.Select(x => x.UserId).Distinct().Count() == 2) // both present
                .Select(g => g.Key)
                .FirstOrDefaultAsync();

            if (existingRoomId != default(Guid))
            {
                // make sure it's not a group room
                var room = await _context.ChatRooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == existingRoomId && !r.IsGroup);
                if (room != null)
                {
                    return Ok(new { roomId = existingRoomId });
                }
            }

            // 3) None found — create safely in a transaction
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var newRoom = new ChatRoom
                {
                    Id = Guid.NewGuid(),
                    Name = "Private Chat",
                    IsGroup = false,
                    CreatedById = userId,
                    CreatedAt = DateTime.UtcNow
                };

                _context.ChatRooms.Add(newRoom);
                await _context.SaveChangesAsync(); // persist room first

                var members = new List<ChatRoomMember>
        {
            new ChatRoomMember { ChatRoomId = newRoom.Id, UserId = userId, JoinedAt = DateTime.UtcNow },
            new ChatRoomMember { ChatRoomId = newRoom.Id, UserId = friendId, JoinedAt = DateTime.UtcNow }
        };

                _context.ChatRoomMembers.AddRange(members);
                await _context.SaveChangesAsync();

                await tx.CommitAsync();

                return Ok(new { roomId = newRoom.Id });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                // Return inner exception text for debugging (remove or sanitize in production)
                return StatusCode(500, new { message = "Failed to create room", detail = ex.InnerException?.Message ?? ex.Message });
            }
        }

        [HttpGet("{roomId}")]
        public async Task<IActionResult> GetChatRoom(Guid roomId)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            // Check if the user is a member of the requested room
            var isMember = await _context.ChatRoomMembers
                .AnyAsync(m => m.ChatRoomId == roomId && m.UserId == userId);

            if (!isMember)
                return Forbid();

            // Fetch the chat rooms the user is in, with last message + participants
            var rooms = await _context.ChatRoomMembers
                .Where(m => m.UserId == userId)
                .Select(m => new
                {
                    m.ChatRoom.Id,
                    m.ChatRoom.Name,
                    m.ChatRoom.IsGroup,
                    LastMessage = m.ChatRoom.Messages
                        .OrderByDescending(msg => msg.Timestamp)
                        .Select(msg => new { msg.Text, msg.Timestamp })
                        .FirstOrDefault(),
                    Participants = m.ChatRoom.Members.Select(mem => new
                    {
                        mem.UserId,
                        mem.User.DisplayName,
                        mem.User.UserName
                    })
                })
                .ToListAsync();

            return Ok(rooms);
        }

        public class FriendRequestDto
        {
            public Guid FriendId { get; set; }
        }
        public class CreateContactDto
        {
            public Guid UserId { get; set; }
            public Guid FriendId { get; set; }
        }
        public class ChatRoomDto
        {
            public Guid Id { get; set; } // or call it ChatRoomId if you want, but must be Guid
            public string Name { get; set; }
            public bool IsGroup { get; set; }

            // Optional extras
            public string Type { get; set; }
            public string LastMessage { get; set; }
            public DateTime? LastMessageTime { get; set; }

            public List<ChatRoomMemberDto> Members { get; set; } = new();
        }
        public class CreateChatRoomDto
        {
            public string Name { get; set; }
            public bool IsGroup { get; set; }
        }

        public class ChatRoomMemberDto
        {
            public Guid UserId { get; set; }
            public string DisplayName { get; set; }
            public string ProfilePictureUrl { get; set; }
        }

        public class ContactDto
        {
            public Guid Id { get; set; }
            public string UserName { get; set; } = "";
            public string DisplayName { get; set; } = "";
            public string? AvatarUrl { get; set; }     // optional
                                                       // public ContactStatus? Status { get; set; } // optional if you want status on client
        }

    }
}
