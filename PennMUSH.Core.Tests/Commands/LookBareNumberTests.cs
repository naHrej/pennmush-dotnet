namespace PennMUSH.Core.Tests.Commands;

using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;
using Xunit;

public class LookBareNumberTests
{
    private readonly ObjectDatabase _db = new();
    private readonly CommandDispatcher _dispatcher = new();

    public LookBareNumberTests()
    {
        var registry = new FunctionRegistry(_db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, registry.Database);
        registry.Evaluator = evaluator;
        _dispatcher.Register(new LookCommandHandler(evaluator), "look");
    }

    [Fact]
    public void Look1_MatchesAThingNamed1AndLeavesPlayer1ForAnAbsoluteDbref()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var one = _db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var ada = _db.CreateObject("Ada", ObjectType.Player, one.Id);
        var token = _db.CreateObject("1", ObjectType.Thing, one.Id);
        Assert.Equal(new Dbref(1), one.Id);

        one.SetAttribute("DESCRIBE", "Number One stands here.", one.Id);
        token.SetAttribute("DESCRIBE", "A small token.", one.Id);
        _db.MoveObject(one.Id, room.Id);
        _db.MoveObject(ada.Id, room.Id);
        _db.MoveObject(token.Id, room.Id);

        var named = _dispatcher.Dispatch(ada.Id, "look 1", _db);
        Assert.Contains("A small token.", named.Notifications);
        Assert.DoesNotContain("Number One stands here.", named.Notifications);

        var absolute = _dispatcher.Dispatch(ada.Id, "look #1", _db);
        Assert.Contains("One", absolute.Notifications);
        Assert.Contains("Number One stands here.", absolute.Notifications);
        Assert.DoesNotContain("A small token.", absolute.Notifications);
    }

    [Fact]
    public void Look1_MatchesAPlayerAliased1WhenNothingIsNamed1()
    {
        var room = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var one = _db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var ada = _db.CreateObject("Ada", ObjectType.Player, one.Id);
        Assert.Equal(new Dbref(1), one.Id);

        one.SetAttribute("ALIAS", "1", one.Id);
        one.SetAttribute("DESCRIBE", "Number One stands here.", one.Id);
        _db.MoveObject(one.Id, room.Id);
        _db.MoveObject(ada.Id, room.Id);

        var looked = _dispatcher.Dispatch(ada.Id, "look 1", _db);

        Assert.Contains("One", looked.Notifications);
        Assert.Contains("Number One stands here.", looked.Notifications);
    }
}
