namespace PennMUSH.Core.Tests.Commands;

using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;
using Xunit;

public class StarPlayerTeleportTests
{
    private readonly ObjectDatabase _db = new();
    private readonly CommandDispatcher _dispatcher;

    public StarPlayerTeleportTests()
    {
        var registry = new FunctionRegistry(_db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, registry.Database);
        registry.Evaluator = evaluator;
        _dispatcher = new CommandDispatcher(evaluator);
        _dispatcher.Register(new TeleportCommandHandler(), "@teleport", "@tel");
        _dispatcher.Register(new ThinkCommandHandler(evaluator), "think");
    }

    [Fact]
    public void TeleportFollowsLocOfAStarredPlayer()
    {
        var here = _db.CreateObject("Here", ObjectType.Room, new Dbref(1));
        var there = _db.CreateObject("There", ObjectType.Room, new Dbref(1));
        var nahrej = _db.CreateObject("Nahrej", ObjectType.Player, new Dbref(1));
        var ada = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        _db.MoveObject(nahrej.Id, there.Id);
        _db.MoveObject(ada.Id, here.Id);

        var thought = _dispatcher.Dispatch(ada.Id, "think loc(*nahrej)", _db);
        Assert.Equal(there.Id.ToString(), thought.Notifications.Single());

        var bracketed = _dispatcher.Dispatch(ada.Id, "@tel [loc(*nahrej)]", _db);
        Assert.Contains("Teleported.", bracketed.Notifications);
        Assert.Equal(there.Id, _db.GetObject(ada.Id)!.Location);

        _db.MoveObject(ada.Id, here.Id);
        var bare = _dispatcher.Dispatch(ada.Id, "@tel loc(*Nahrej)", _db);
        Assert.Contains("Teleported.", bare.Notifications);
        Assert.Equal(there.Id, _db.GetObject(ada.Id)!.Location);
    }
}
