using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyFlow.Controllers;
using StudyFlow.Models;

namespace StudyFlow.Tests.Controllers;

public class RoomControllerTests
{
    private StudyFlowDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<StudyFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new StudyFlowDbContext(options);
    }

    [Fact]
    public async Task Index_ReturnsRoomsInView()
    {
        // Arrange
        var context = CreateContext();

        context.Rooms.AddRange(
            new Room
            {
                Id = 1,
                Name = "Room B",
                Location = "Building A",
                Capacity = 4
            },
            new Room
            {
                Id = 2,
                Name = "Room A",
                Location = "Building B",
                Capacity = 6
            }
        );

        await context.SaveChangesAsync();

        var controller = new RoomController(context);

        // Act
        var result = await controller.Index(null, null, null, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);

        var rooms = Assert.IsAssignableFrom<IEnumerable<Room>>(
            viewResult.Model
        );

        Assert.Equal(2, rooms.Count());
        Assert.Equal("Room A", rooms.First().Name);
    }

    [Fact]
    public async Task Details_WithValidId_ReturnsRoom()
    {
        // Arrange
        var context = CreateContext();

        var room = new Room
        {
            Id = 1,
            Name = "Room 1",
            Location = "Building A",
            Capacity = 8
        };

        context.Rooms.Add(room);
        await context.SaveChangesAsync();

        var controller = new RoomController(context);

        // Act
        var result = await controller.Details(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Room>(viewResult.Model);

        Assert.Equal(1, model.Id);
        Assert.Equal("Room 1", model.Name);
    }

    [Fact]
    public async Task Details_WithInvalidId_ReturnsNotFound()
    {
        // Arrange
        var context = CreateContext();
        var controller = new RoomController(context);

        // Act
        var result = await controller.Details(0);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DeleteConfirmed_WithExistingBooking_DoesNotDeleteRoom()
    {
        // Arrange
        using var context = CreateContext();

        var room = new Room
        {
            Id = 1,
            Name = "Room 1",
            Location = "Pilestredet 32",
            Capacity = 4
        };

        context.Rooms.Add(room);

        context.Bookings.Add(new Booking
        {
            UserId = "test-user",
            RoomId = 1,
            StartTime = new DateTime(2026, 12, 10, 10, 0, 0),
            EndTime = new DateTime(2026, 12, 10, 12, 0, 0)
        });

        await context.SaveChangesAsync();

        var controller = new RoomController(context);

        // Act
        var result = await controller.DeleteConfirmed(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("Delete", viewResult.ViewName);

        // The room must still exist in the database
        Assert.True(await context.Rooms.AnyAsync(r => r.Id == 1));
    }

    [Fact]
    public async Task Create_WithValidRoom_SavesRoom()
    {
        // Arrange
        using var context = CreateContext();

        var room = new Room
        {
            Name = "Room 12",
            Location = "Pilestredet 32",
            Capacity = 8,
            Description = "Study room"
        };

        var controller = new RoomController(context);

        // Act
        var result = await controller.Create(room);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);

        var savedRoom = await context.Rooms
            .FirstOrDefaultAsync(r => r.Name == "Room 12");

        Assert.NotNull(savedRoom);
        Assert.Equal(8, savedRoom.Capacity);
    }


}