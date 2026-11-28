
using Microsoft.AspNetCore.Mvc;
using StudyFlow.Controllers;
using StudyFlow.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using StudyFlow.Models;
using StudyFlow.DAL;

namespace StudyFlow.Tests.Controllers;

public class BookingControllerTests
{
    // Her skal vi skrive testene våre
    [Fact]
    public void Create_WhenRoomIdIsMissing_RedirectsToRoomIndex()
    {
        // Arrange
        var controller = new BookingController(null!, null!, null!);

        // Act
        var result = controller.Create((int?)null);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Room", redirect.ControllerName);
    }

    [Fact]
    public void Create_WhenRoomIdIsValid_ReturnsViewWithRoomId()
    {
        // Arrange
        var controller = new BookingController(null!, null!, null!);
        int roomId = 101;

        // Act
        var result = controller.Create(roomId);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<BookingCreateViewModel>(
            viewResult.Model);

        Assert.Equal(roomId, model.RoomId);
    }

    [Fact]
    public async Task Create_WhenEndTimeBeforeStartTime_ReturnsViewWithError()

    {
        // Arrange

        var startTime = DateTime.Now.AddDays(1);

        var model = new BookingCreateViewModel
        {
            RoomId = 101,
            StartTime = startTime,
            EndTime = startTime.AddHours(-1)
        };
        var testUser = new ClaimsPrincipal(
              new ClaimsIdentity(
                  new[]
                  {
                new Claim(ClaimTypes.NameIdentifier, "test-user-1")
                  },
                  "TestAuthentication"
              )
          );

        var mockUserStore =
            Substitute.For<IUserStore<IdentityUser>>();

        var userManager = new UserManager<IdentityUser>(
            mockUserStore,
            Options.Create(new IdentityOptions()),
            null!,
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            null!,
            new IdentityErrorDescriber(),
            null!,
            null!
        );

        var controller = new BookingController(
            userManager,
            null!,
            null!
        );

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = testUser
            }
        };

        // Act
        var result = await controller.Create(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);

        Assert.Same(model, viewResult.Model);

        Assert.False(controller.ModelState.IsValid);

        Assert.True(controller.ModelState.ContainsKey(
            nameof(BookingCreateViewModel.EndTime)));
    }

    private static StudyFlowDbContext CreateTestDb()
    {
        var options = new DbContextOptionsBuilder<StudyFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new StudyFlowDbContext(options);
    }

    private static BookingController CreateTestController(StudyFlowDbContext db)
    {
        var store = Substitute.For<IUserStore<IdentityUser>>();

        var userManager = new UserManager<IdentityUser>(
            store,
            Options.Create(new IdentityOptions()),
            null!,
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            null!,
            new IdentityErrorDescriber(),
            null!,
            null!
        );

        var controller = new BookingController(
              userManager, db, new BookingRepository(db));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, "test-user-1") },
                    "TestAuthentication"))
            }
        };

        return controller;
    }

    // Test 4: Avviser overlappende booking
    [Fact]
    public async Task Create_WhenBookingOverlaps_ReturnsError()
    {
        using var db = CreateTestDb();
        var start = DateTime.Now.AddDays(1);

        db.Rooms.Add(new Room { Id = 1, Name = "Room A", Capacity = 4 });
        db.Bookings.Add(new Booking
        {
            UserId = "test-user-1",
            RoomId = 1,
            StartTime = start,
            EndTime = start.AddHours(2)
        });
        await db.SaveChangesAsync();

        var controller = CreateTestController(db);

        var model = new BookingCreateViewModel
        {
            RoomId = 1,
            StartTime = start.AddHours(1),
            EndTime = start.AddHours(3)
        };

        var result = await controller.Create(model);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.True(controller.ModelState.ContainsKey(nameof(model.RoomId)));
        Assert.Equal(1, await db.Bookings.CountAsync());
    }

    // Test 5: Godtar booking uten overlapp
    [Fact]
    public async Task Create_WhenRoomIsAvailable_SavesBooking()
    {
        using var db = CreateTestDb();
        var start = DateTime.Now.AddDays(1);

        db.Rooms.Add(new Room { Id = 1, Name = "Room A", Capacity = 4 });
        db.Bookings.Add(new Booking
        {
            UserId = "test-user-1",
            RoomId = 1,
            StartTime = start,
            EndTime = start.AddHours(2)
        });
        await db.SaveChangesAsync();

        var controller = CreateTestController(db);

        var model = new BookingCreateViewModel
        {
            RoomId = 1,
            StartTime = start.AddHours(2),
            EndTime = start.AddHours(4)
        };

        var result = await controller.Create(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Confirmed", view.ViewName);
        Assert.Equal(2, await db.Bookings.CountAsync());
    }


}

