namespace PennMUSH.Core.Tests.Commands;

using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;
using Xunit;

public class PercentSubstitutionCommandTests
{
    private readonly ObjectDatabase _db = new();
    private readonly CommandDispatcher _dispatcher;

    public PercentSubstitutionCommandTests()
    {
        var registry = new FunctionRegistry(_db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, registry.Database);
        registry.Evaluator = evaluator;
        _dispatcher = new CommandDispatcher(evaluator);
        _dispatcher.Register(new ThinkCommandHandler(evaluator), "think");
        _dispatcher.Register(new SwitchCommandHandler(_dispatcher, evaluator), "@switch", "@sw");
    }

    [Fact]
    public void ThinkPercentC_ReportsTheCommandBeforeEvaluation()
    {
        var ada = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));

        var result = _dispatcher.Dispatch(ada.Id, "think %c", _db);

        Assert.Equal("think %c", result.Notifications.Single());
    }

    [Fact]
    public void SwitchAction_SeesTheRawAndEvaluatedCommand()
    {
        var ada = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));

        var raw = _dispatcher.Dispatch(ada.Id, "@switch [add(1,1)]=2,think %c", _db);
        Assert.Equal("@switch [add(1,1)]=2,think %c", raw.Notifications.Single());

        var evaluated = _dispatcher.Dispatch(ada.Id, "@switch [add(1,1)]=2,think %u", _db);
        Assert.Equal("@switch 2=2,think %u", evaluated.Notifications.Single());
    }

    [Fact]
    public void ListenerAction_SeesTheCommandThePlayerTyped()
    {
        var hall = _db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var ada = _db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var lamp = _db.CreateObject("Lamp", ObjectType.Thing, ada.Id);
        _db.MoveObject(ada.Id, hall.Id);
        _db.MoveObject(lamp.Id, hall.Id);
        lamp.SetAttribute("PING", "$ping:heard %c", ada.Id);

        var result = _dispatcher.Dispatch(ada.Id, "ping", _db);

        Assert.Contains("heard ping", result.Notifications);
    }
}
