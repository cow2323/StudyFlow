using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyFlow.Models;
using StudyFlow.ViewModels;
using StudyFlow.DAL;


namespace StudyFlow.Controllers
{
    public class BookingController : Controller
    {
        private readonly StudyFlowDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IBookingRepository _bookingRepository;

        public BookingController(UserManager<IdentityUser> userManager,
               StudyFlowDbContext context,
               IBookingRepository bookingRepository)
        {
            _context = context;
            _userManager = userManager;
            _bookingRepository = bookingRepository;
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Index()
        {

            string? userId = _userManager.GetUserId(User);
            if (userId == null) return RedirectToAction("Login", "User");


            var bookings = await _context.Bookings
                .Where(b => b.UserId == userId)
                .OrderBy(b => b.StartTime)
                .ToListAsync();

            return View(bookings);
        }

        // Display all bookings for Admin
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ManageBookings()
        {
            // Get all bookings regardless of owner
            var bookings = await _context.Bookings
                .AsNoTracking()
                .OrderBy(b => b.StartTime)
                .ToListAsync();

            // Get user emails for the Admin booking overview
            var users = await _context.Users
                .AsNoTracking()
                .Select(u => new { u.Id, u.Email })
                .ToListAsync();

            ViewBag.UserEmails = users.ToDictionary(
                u => u.Id,
                u => u.Email ?? "Unknown user");


            return View(bookings);
        }

        // Display the Admin Edit Booking form
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminEdit(int id)
        {
            // Admin can find bookings regardless of owner
            var booking = await _context.Bookings
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id);

            if (booking == null)
            {
                return NotFound();
            }

            return View(booking);
        }


        [HttpGet]
        [Authorize]
        public IActionResult Create(int? roomId)

        {
            if (!roomId.HasValue || roomId.Value <= 0)
            {
                return RedirectToAction("Index", "Room");
            }

            return View(new BookingCreateViewModel
            {
                RoomId = roomId.Value,
                StartTime = DateTime.Now.AddHours(1),
                EndTime = DateTime.Now.AddHours(2)
            });
        }


        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BookingCreateViewModel model)
        {


            //Get User 


            string? userId = _userManager.GetUserId(User);


            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "User");
            }
            if (model.StartTime < DateTime.Now)
            {
                ModelState.AddModelError(
                    nameof(model.StartTime),
                    "Du kan ikke booke et rom i fortiden.");
            }

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError(
                    nameof(model.EndTime),
                    "Sluttid må være etter starttid.");
            }

            if (ModelState.IsValid)
            {

                bool overlap = await _bookingRepository.HasOverlapAsync(
                    model.RoomId,
                    model.StartTime,
                    model.EndTime);


                if (overlap)
                {
                    ModelState.AddModelError(
                        nameof(model.RoomId),
                        "Rommet er allerede booket.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }


            // Check if the room exists
            var room = await _context.Rooms.FindAsync(model.RoomId);

            if (room == null)
            {
                return NotFound();
            }

            // Create and save the booking
            var booking = new Booking
            {
                UserId = userId,
                RoomId = model.RoomId,
                StartTime = model.StartTime,
                EndTime = model.EndTime
            };

            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            // Show booking confirmation
            var confirmedViewModel = new BookingConfirmedViewModel
            {
                RoomId = booking.RoomId,
                StartTime = booking.StartTime,
                EndTime = booking.EndTime,
                Capacity = room.Capacity
            };

            return View("Confirmed", confirmedViewModel);
        }


        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
            string? userId = _userManager.GetUserId(User);
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId);

            if (booking == null)
            {
                return NotFound();
            }

            return View(booking);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,RoomId,StartTime,EndTime")] Booking booking)
        {
            if (id != booking.Id)
            {
                return NotFound();
            }

            if (booking.EndTime <= booking.StartTime)
            {
                ModelState.AddModelError(
                    nameof(Booking.EndTime),
                    "Sluttid må være etter starttid.");
            }

            var overlap = await _context.Bookings.AnyAsync(b =>
                b.Id != booking.Id &&
                b.RoomId == booking.RoomId &&
                b.StartTime < booking.EndTime &&
                booking.StartTime < b.EndTime);

            if (overlap)
            {
                ModelState.AddModelError(
                    nameof(Booking.RoomId),
                    "Rommet er allerede booket i dette tidsrommet.");
            }
            ModelState.Remove(nameof(Booking.UserId));


            if (!ModelState.IsValid)
            {
                return View(booking);
            }

            // Only the booking owner can update the booking
            string? userId = _userManager.GetUserId(User);

            var existingBooking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId);

            if (existingBooking == null)
            {
                return NotFound();
            }

            existingBooking.RoomId = booking.RoomId;
            existingBooking.StartTime = booking.StartTime;
            existingBooking.EndTime = booking.EndTime;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Delete(int id)
        {
            string? userId = _userManager.GetUserId(User);
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id && b.UserId == userId);

            if (booking == null) return NotFound();

            if (booking != null)
            {
                _context.Bookings.Remove(booking);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }
    }
}