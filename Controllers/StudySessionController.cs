using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyFlow.DAL;
using StudyFlow.Models;
using StudyFlow.ViewModels;

namespace StudyFlow.Controllers;


public class StudySessionController : Controller
{

    StudyFlowDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IStudySessionRepository _sessionRepository;


    public StudySessionController(
        UserManager<IdentityUser> userManager,
        StudyFlowDbContext context,
        IStudySessionRepository sessionRepository)
    {
        _context = context;
        _userManager = userManager;
        _sessionRepository = sessionRepository;
    }






    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Index()
    {

        var sessions = await _sessionRepository.GetAllAsync();

        return View(sessions);
    }
    // Load all rooms from the database for the dropdown list
    /* [HttpGet]
    [Authorize]
    public async Task<IActionResult> Create()
    {
        ViewBag.Rooms = await _context.Rooms
            .OrderBy(r => r.Name)
            .ToListAsync();

        return View(new StudySessionViewModel
        {
            StartTime = DateTime.Now.AddHours(1),
            EndTime = DateTime.Now.AddHours(2)
        });
    }
 */

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Create()
    {
        // Load rooms from the database, sorted by ID
        ViewBag.Rooms = await _context.Rooms
            .OrderBy(r => r.Id)
            .ToListAsync();

        return View(new StudySessionViewModel
        {
            StartTime = DateTime.Now.AddHours(1),
            EndTime = DateTime.Now.AddHours(2)
        });
    }


    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudySessionViewModel model)
    {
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
            bool overlap = await _context.Bookings.AnyAsync(b =>
                b.RoomId == model.RoomId &&
                b.StartTime < model.EndTime &&
                model.StartTime < b.EndTime);

            if (overlap)
            {
                ModelState.AddModelError(
                    nameof(model.RoomId),
                    "Rommet er allerede booket.");
            }
        }


        /*  if (!ModelState.IsValid)
         {
             return View(model);
         } */
         
        if (!ModelState.IsValid)
        {
            // Reload rooms when validation fails
            ViewBag.Rooms = await _context.Rooms
                .OrderBy(r => r.Id)
                .ToListAsync();

            return View(model);
        }

        Booking booking = new Booking
        {
            UserId = userId,
            RoomId = model.RoomId,
            StartTime = model.StartTime,
            EndTime = model.EndTime
        };





        StudySession studySession = new StudySession
        {
            RoomId = model.RoomId,
            Course = model.Course,

            BookingReference = booking,
            Topic = model.Topic,
            Description = model.Description,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            IsPublic = true // model currently ALWAYS PUBLIC


        };


        StudySessionParticipant creator = new StudySessionParticipant
        {
            UserId = userId,
            Session = studySession,
            IsHost = true


        };



        //studySession.Participants.Add(creator);


        _context.Bookings.Add(booking);

        studySession.Participants.Add(creator);

        _context.StudySessions.Add(studySession);

        _context.StudySessionParticipants.Add(creator);







        await _context.SaveChangesAsync();



        return RedirectToAction("Index", "StudySession");
    }


    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Edit(int id)
    {
        var session = await _context.StudySessions.FindAsync(id);

        if (session == null)
        {
            return NotFound();
        }

        string? userId = _userManager.GetUserId(User);

        bool isHost = userId != null &&
            await _context.StudySessionParticipants.AnyAsync(p =>
                p.Session.Id == id &&
                p.UserId == userId &&
                p.IsHost);

        if (!isHost)
        {
            return Forbid();
        }

        // Prevent editing past study sessions
        if (session.EndTime <= DateTime.Now)
        {
            return BadRequest("Past study sessions cannot be edited.");
        }

        return View(session);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Edit(int id,
[Bind("Id,RoomId,Course,Topic,Description,StartTime,EndTime,IsPublic,Participants")] StudySession session)
    {
        if (id != session.Id) return NotFound();

        // BookingReference is "required" but not bound, so don't let it invalidate the model
        ModelState.Remove(nameof(StudySession.BookingReference));

        if (session.EndTime <= session.StartTime)
            ModelState.AddModelError(nameof(session.EndTime), "Sluttid må være etter starttid.");

        var existing = await _context.StudySessions
            .Include(s => s.BookingReference)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (existing == null) return NotFound();

        var host = await _context.StudySessionParticipants
            .FirstOrDefaultAsync(p => p.IsHost && p.Session.Id == existing.Id);
        if (_userManager.GetUserId(User) != host?.UserId) return Forbid();

        // Prevent editing past study sessions

        if (existing.EndTime <= DateTime.Now)
        {
            return BadRequest("Past study sessions cannot be edited.");
        }

        bool overlap = await _context.Bookings.AnyAsync(b =>
            b.Id != existing.BookingReference.Id &&
            b.RoomId == session.RoomId &&
            b.StartTime < session.EndTime &&
            session.StartTime < b.EndTime);
        if (overlap)
            ModelState.AddModelError(nameof(session.RoomId), "Rommet er allerede booket i dette tidsrommet.");

        if (!ModelState.IsValid) return View(session);

        // Update the booking in place 
        existing.BookingReference.RoomId = session.RoomId;
        existing.BookingReference.StartTime = session.StartTime;
        existing.BookingReference.EndTime = session.EndTime;

        existing.RoomId = session.RoomId;
        existing.StartTime = session.StartTime;
        existing.EndTime = session.EndTime;
        existing.Course = session.Course;
        existing.Topic = session.Topic;
        existing.Description = session.Description;
        existing.IsPublic = session.IsPublic;

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> AddUser(int id)
    {
        // Find the study session
        var session = await _sessionRepository.GetStudySessionById(id);
        string? userId = _userManager.GetUserId(User);

        if (userId == null)
            return BadRequest();

        // Prevent duplicate participation
        bool alreadyJoined = await _context.StudySessionParticipants
            .AnyAsync(p => p.UserId == userId && p.Session.Id == id);

        if (alreadyJoined)
            return RedirectToAction(nameof(Index));

        // Check room capacity
        Room? room = await _context.Rooms.FindAsync(session.RoomId);

        if (room == null)
            return NotFound();

        if (room.Capacity <= session.Participants.Count)
        {
            ModelState.AddModelError("", "Session at full capacity");
            return RedirectToAction(nameof(Index));
        }

        // Only public sessions can be joined
        if (!session.IsPublic)
        {
            ModelState.AddModelError("", "Session is private");
            return RedirectToAction(nameof(Index));
        }

        // Add participant
        var newParticipant = new StudySessionParticipant
        {
            Session = session,
            UserId = userId,
            IsHost = false
        };

        session.Participants.Add(newParticipant);
        _context.StudySessionParticipants.Add(newParticipant);

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }


    // DELETE STUDY SESSION
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = _userManager.GetUserId(User);

        if (userId == null)
            return Challenge();

        var session = await _context.StudySessions
            .Include(s => s.Participants)
            .Include(s => s.BookingReference)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (session == null)
            return NotFound();

        // Prevent deleting past study sessions
        if (session.EndTime <= DateTime.Now)
        {
            return BadRequest("Past study sessions cannot be deleted.");
        }

        // Only the host can delete the session

        bool isHost = session.Participants.Any(p =>
            p.UserId == userId && p.IsHost);

        if (!isHost)
            return Forbid();

        var booking = session.BookingReference;

        // Remove related participants, session and booking
        _context.StudySessionParticipants.RemoveRange(session.Participants);
        _context.StudySessions.Remove(session);
        _context.Bookings.Remove(booking);

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

}
