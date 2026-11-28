using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyFlow.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging.Abstractions;

namespace StudyFlow.Controllers
{
    public class RoomController : Controller
    {

        private readonly StudyFlowDbContext _context;
        private readonly ILogger<RoomController> _logger;

        public RoomController(
            StudyFlowDbContext context,
            ILogger<RoomController>? logger = null)
        {
            _context = context;
            _logger = logger ?? NullLogger<RoomController>.Instance;
        }


        [HttpGet]
        public async Task<IActionResult> Index(
     string? searchTerm,
     DateTime? selectedDate,
     TimeSpan? selectedTime,
     string? availability)
        {
            var roomsQuery = _context.Rooms.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var normalizedSearch = searchTerm
                    .Trim()
                    .Replace(" ", "")
                    .ToLower();

                roomsQuery = roomsQuery.Where(r =>
                    r.Name.Replace(" ", "").ToLower().Contains(normalizedSearch) ||
                    r.Location.ToLower().Contains(searchTerm.Trim().ToLower()));
            }

            var unavailableRoomIds = new List<int>();

            if (selectedDate.HasValue && selectedTime.HasValue)
            {
                var selectedDateTime = selectedDate.Value.Date + selectedTime.Value;

                unavailableRoomIds = await _context.Bookings
                    .Where(b =>
                        b.StartTime <= selectedDateTime &&
                        b.EndTime > selectedDateTime)
                    .Select(b => b.RoomId)
                    .Distinct()
                    .ToListAsync();

                if (availability == "available")
                {
                    roomsQuery = roomsQuery.Where(r =>
                        !unavailableRoomIds.Contains(r.Id));
                }
                else if (availability == "unavailable")
                {
                    roomsQuery = roomsQuery.Where(r =>
                        unavailableRoomIds.Contains(r.Id));
                }
            }


            var rooms = (await roomsQuery.ToListAsync())
                .OrderBy(r =>
                    int.TryParse(r.Name.Replace("Room ", ""), out int number)
                        ? number
                        : int.MaxValue)
                .ThenBy(r => r.Name)
                .ToList();


            ViewBag.UnavailableRoomIds = unavailableRoomIds;

            return View(rooms);
        }
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            if (id <= 0)
            {
                return NotFound();
            }

            var room = await _context.Rooms.FindAsync(id);

            if (room == null)
            {
                return NotFound();
            }

            return View(room);
        }
        //Zein
        // Display the Create Room form
        // Only Admin can create rooms
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            return View(new Room
            {
                Capacity = 4
            });
        }

        // Validate and save a new room
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Location,Capacity,Description")] Room room)
        {
            // Remove extra spaces
            room.Name = room.Name?.Trim() ?? string.Empty;
            room.Location = room.Location?.Trim() ?? string.Empty;

            // Validate required fields
            if (string.IsNullOrWhiteSpace(room.Name))
            {
                ModelState.AddModelError(
                    nameof(Room.Name),
                    "Room name is required.");
            }

            if (string.IsNullOrWhiteSpace(room.Location))
            {
                ModelState.AddModelError(
                    nameof(Room.Location),
                    "Location is required.");
            }

            if (room.Capacity < 1)
            {
                ModelState.AddModelError(
                    nameof(Room.Capacity),
                    "Capacity must be at least 1.");
            }




            // Prevent duplicate room names
            if (!string.IsNullOrWhiteSpace(room.Name))
            {
                bool exists = await _context.Rooms.AnyAsync(r =>
                    r.Name.ToLower() == room.Name.ToLower());

                if (exists)
                {
                    _logger.LogWarning(
                        "Room creation rejected: duplicate room name {RoomName}",
                        room.Name);

                    ModelState.AddModelError(
                        nameof(Room.Name),
                        "A room with this name already exists.");
                }
            }


            // Return the form if validation fails
            if (!ModelState.IsValid)
            {
                return View(room);
            }

            // Save the new room to the database
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Display the form for editing an existing room
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            // Find the room in the database
            var room = await _context.Rooms.FindAsync(id);

            if (room == null)
            {
                return NotFound();
            }

            return View(room);
        }

        // Validate and update an existing room
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Location,Capacity,Description")] Room model)
        {
            // Check that the IDs match
            if (id != model.Id)
            {
                return BadRequest();
            }

            // Find the existing room
            var room = await _context.Rooms.FindAsync(id);

            if (room == null)
            {
                return NotFound();
            }

            // Remove extra spaces
            var name = model.Name?.Trim() ?? string.Empty;
            var location = model.Location?.Trim() ?? string.Empty;

            // Validate room information
            if (string.IsNullOrWhiteSpace(name))
            {
                ModelState.AddModelError(
                    nameof(Room.Name),
                    "Room name is required.");
            }

            if (string.IsNullOrWhiteSpace(location))
            {
                ModelState.AddModelError(
                    nameof(Room.Location),
                    "Location is required.");
            }

            if (model.Capacity < 1)
            {
                ModelState.AddModelError(
                    nameof(Room.Capacity),
                    "Capacity must be at least 1.");
            }

            // Check for duplicate names, excluding this room
            if (!string.IsNullOrWhiteSpace(name))
            {
                bool exists = await _context.Rooms.AnyAsync(r =>
                    r.Id != id &&
                    r.Name.ToLower() == name.ToLower());

                if (exists)
                {
                    ModelState.AddModelError(
                        nameof(Room.Name),
                        "A room with this name already exists.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Update the existing room without changing its ID
            room.Name = name;
            room.Location = location;
            room.Capacity = model.Capacity;
            room.Description = model.Description;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Display the confirmation page for deleting a room
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            // Find the room
            var room = await _context.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);

            if (room == null)
            {
                return NotFound();
            }

            // Check if the room has bookings or study sessions
            bool hasBookings = await _context.Bookings
                .AnyAsync(b => b.RoomId == id);

            bool hasSessions = await _context.StudySessions
                .AnyAsync(s => s.RoomId == id);

            // Prevent deletion if the room is in use
            ViewBag.HasBookings = hasBookings || hasSessions;

            return View(room);
        }

        // Delete a room if it has no related bookings or study sessions
        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            // Find the room
            var room = await _context.Rooms.FindAsync(id);

            if (room == null)
            {
                return NotFound();
            }

            // Prevent deleting rooms that are in use
            bool hasBookings = await _context.Bookings
                .AnyAsync(b => b.RoomId == id);

            bool hasSessions = await _context.StudySessions
                .AnyAsync(s => s.RoomId == id);

            if (hasBookings || hasSessions)
            {
                ViewBag.HasBookings = true;
                return View("Delete", room);
            }

            // Remove the room from the database
            _context.Rooms.Remove(room);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> Availability(int id, DateTime date)
        {
            if (id <= 0 || !await _context.Rooms.AnyAsync(r => r.Id == id))
            {
                return NotFound();
            }

            var dayStart = date.Date;
            var dayEnd = dayStart.AddDays(1);

            // Find bookings that overlap the selected date
            var bookings = await _context.Bookings
                .AsNoTracking()
                .Where(b =>
                    b.RoomId == id &&
                    b.StartTime < dayEnd &&
                    b.EndTime > dayStart)
                .Select(b => new { b.StartTime, b.EndTime })
                .ToListAsync();

            // Convert booked periods to minutes on the timeline
            var periods = bookings
                .Select(b => new
                {
                    startMinute = (int)Math.Max(
                        0,
                        Math.Floor((b.StartTime - dayStart).TotalMinutes)),

                    endMinute = (int)Math.Min(
                        1440,
                        Math.Ceiling((b.EndTime - dayStart).TotalMinutes))
                })
                .OrderBy(p => p.startMinute)
                .ToList();

            return Json(periods);
        }


    }
}