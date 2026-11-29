namespace PennMUSH.Core.Tests.Commands;

using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;

public class HtmlLookSectionTests
{
    private readonly ObjectDatabase _db = new();
    private readonly CommandDispatcher _dispatcher = new();

    public HtmlLookSectionTests()
    {
        var registry = new FunctionRegistry(_db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, registry.Database);
        registry.Evaluator = evaluator;
        _dispatcher.Register(new LookCommandHandler(evaluator, _ => true), "look");
    }

    [Fact]
    public void HtmlLookAtARoomIsOneSectionOfTheLookParts()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        room.SetAttribute("DESCRIBE", "Stone and torchlight.", new Dbref(1));
        room.SetAttribute("SUCCESS", "The air is cold.", new Dbref(1));
        var player = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var lamp = _db.CreateObject("Lamp", ObjectType.Thing, new Dbref(1));
        var north = _db.CreateObject("North;n", ObjectType.Exit, new Dbref(1));
        _db.MoveObject(player.Id, room.Id);
        _db.MoveObject(lamp.Id, room.Id);
        _db.AttachExit(room.Id, north.Id);

        var ctx = _dispatcher.Dispatch(player.Id, "look", _db);

        var section = Assert.Single(ctx.TargetedNotifications, note => note.SectionClass != null);
        Assert.Equal("ROOM", section.SectionClass);
        Assert.Equal(NotificationScope.Self, section.Scope);
        Assert.Contains("Hall", section.Message);
        Assert.Contains("Stone and torchlight.", section.Message);
        Assert.Contains("The air is cold.", section.Message);
        Assert.Contains("Contents:", section.Message);
        Assert.Contains("Lamp", section.Message);
        Assert.Contains("Obvious exits:", section.Message);
        Assert.Contains("North", section.Message);
        Assert.DoesNotContain("<section", section.Message);
    }

    [Fact]
    public void HtmlLookAtAZoneUsesTheZoneClass()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var player = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var beacon = _db.CreateObject("Beacon", ObjectType.Thing, new Dbref(1));
        _db.MoveObject(player.Id, room.Id);
        _db.MoveObject(beacon.Id, room.Id);
        room.Zone = beacon.Id;

        var ctx = _dispatcher.Dispatch(player.Id, "look Beacon", _db);

        var section = Assert.Single(ctx.TargetedNotifications, note => note.SectionClass != null);
        Assert.Equal("ZONE", section.SectionClass);
        Assert.Contains("Beacon", section.Message);
        Assert.Contains("You see nothing special.", section.Message);
    }

    [Fact]
    public void OdescribeStaysOutsideTheSection()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var player = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var statue = _db.CreateObject("Statue", ObjectType.Thing, new Dbref(1));
        statue.SetAttribute("ODESCRIBE", "Ada studies the statue.", new Dbref(1));
        _db.MoveObject(player.Id, room.Id);
        _db.MoveObject(statue.Id, room.Id);

        var ctx = _dispatcher.Dispatch(player.Id, "look Statue", _db);

        var section = Assert.Single(ctx.TargetedNotifications, note => note.SectionClass == "THING");
        Assert.DoesNotContain("Ada studies the statue.", section.Message);
        Assert.Contains(ctx.TargetedNotifications, note =>
            note.Scope == NotificationScope.RoomExcept && note.Message == "Ada studies the statue.");
    }
}
