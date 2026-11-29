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
        Assert.Contains("<div class='name'>Hall</div>", section.Message);
        Assert.Contains("<div class='description'>Stone and torchlight.</div>", section.Message);
        Assert.Contains("<div class='success'>The air is cold.</div>", section.Message);
        Assert.Contains("<div class='contents'>", section.Message);
        Assert.Contains("Lamp", section.Message);
        Assert.Contains("<div class='exits'>", section.Message);
        Assert.Contains("North", section.Message);
        Assert.DoesNotContain("<section", section.Message);
    }

    [Fact]
    public void ASetFormatReplacesTheDefaultDiv()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        room.SetAttribute("DESCRIBE", "Stone and torchlight.", new Dbref(1));
        room.SetAttribute("NAMEFORMAT", "<span class='title'>Styled</span>", new Dbref(1));
        room.SetAttribute("DESCFORMAT", "<fieldset><legend>About</legend>%0</fieldset>", new Dbref(1));
        room.SetAttribute("CONFORMAT", "<fieldset><legend>Contents</legend>custom</fieldset>", new Dbref(1));
        room.SetAttribute("EXITFORMAT", "<fieldset><legend>Exits</legend>custom</fieldset>", new Dbref(1));
        var player = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var lamp = _db.CreateObject("Lamp", ObjectType.Thing, new Dbref(1));
        var north = _db.CreateObject("North;n", ObjectType.Exit, new Dbref(1));
        _db.MoveObject(player.Id, room.Id);
        _db.MoveObject(lamp.Id, room.Id);
        _db.AttachExit(room.Id, north.Id);

        var ctx = _dispatcher.Dispatch(player.Id, "look", _db);
        var section = Assert.Single(ctx.TargetedNotifications, note => note.SectionClass == "ROOM");

        Assert.Contains("<span class='title'>Styled</span>", section.Message);
        Assert.Contains("<fieldset><legend>About</legend>Stone and torchlight.</fieldset>", section.Message);
        Assert.Contains("<fieldset><legend>Contents</legend>custom</fieldset>", section.Message);
        Assert.Contains("<fieldset><legend>Exits</legend>custom</fieldset>", section.Message);
        Assert.DoesNotContain("<div class='name'>", section.Message);
        Assert.DoesNotContain("<div class='description'>", section.Message);
        Assert.DoesNotContain("<div class='contents'>", section.Message);
        Assert.DoesNotContain("<div class='exits'>", section.Message);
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
        Assert.Contains("<div class='name'>Beacon</div>", section.Message);
        Assert.Contains("<div class='description'>You see nothing special.</div>", section.Message);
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
