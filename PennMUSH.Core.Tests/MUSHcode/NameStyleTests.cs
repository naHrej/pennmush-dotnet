namespace PennMUSH.Core.Tests.MUSHcode;

using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;
using Xunit;

public class NameStyleTests
{
    [Fact]
    public void NameStyle_FeedsNameFormatAndFallsBackWhenBlank()
    {
        var db = new ObjectDatabase();
        var lamp = db.CreateObject("Lamp", ObjectType.Thing, new Dbref(1));
        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        var ctx = new EvaluationContext(executor: lamp.Id, enactor: lamp.Id);
        string style = "[namestyle(" + lamp.Id + ")]";
        string format = "[nameformat(" + lamp.Id + ")]";

        Assert.Equal("Lamp", evaluator.Evaluate(style, ctx));
        Assert.Equal("Lamp", evaluator.Evaluate(format, ctx));

        lamp.SetAttribute("NAMESTYLE", "   ", lamp.Id);
        lamp.SetAttribute("NAMEFORMAT", "<%1>", lamp.Id);
        Assert.Equal("Lamp", evaluator.Evaluate(style, ctx));
        Assert.Equal("<Lamp>", evaluator.Evaluate(format, ctx));

        lamp.SetAttribute("NAMESTYLE", "~%1", lamp.Id);
        Assert.Equal("~Lamp", evaluator.Evaluate(style, ctx));
        Assert.Equal("<~Lamp>", evaluator.Evaluate(format, ctx));
    }

    [Fact]
    public void NameStyle_IsInheritedLikeNameFormat()
    {
        var db = new ObjectDatabase();
        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var ancestor = db.CreateObject("Thing Ancestor", ObjectType.Thing, god.Id);
        var lamp = db.CreateObject("Lamp", ObjectType.Thing, god.Id);
        lamp.SetParents(new[] { ancestor.Id }, db);
        ancestor.SetAttribute("NAMESTYLE", "*%1*", god.Id);

        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        var ctx = new EvaluationContext(executor: god.Id, enactor: god.Id);

        Assert.Equal("*Lamp*", evaluator.Evaluate("[namestyle(" + lamp.Id + ")]", ctx));
        Assert.Equal("*Lamp*", evaluator.Evaluate("[nameformat(" + lamp.Id + ")]", ctx));
    }

    [Fact]
    public void LookContents_UseNameStyleAndNotNameFormatLayout()
    {
        var db = new ObjectDatabase();
        var hall = db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var ada = db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        var bea = db.CreateObject("Bea", ObjectType.Player, ada.Id);
        bea.Owner = bea.Id;
        var lamp = db.CreateObject("Lamp", ObjectType.Thing, ada.Id);
        lamp.SetAttribute("NAMESTYLE", "*%1*", ada.Id);
        lamp.SetAttribute("NAMEFORMAT", "<div class='name'>%1</div>", ada.Id);
        db.MoveObject(bea.Id, hall.Id);
        db.MoveObject(lamp.Id, hall.Id);

        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        var dispatcher = new CommandDispatcher(evaluator);
        dispatcher.Register(new LookCommandHandler(evaluator), "look");

        var result = dispatcher.Dispatch(bea.Id, "look", db);

        Assert.Contains("  *Lamp*", result.Notifications);
        Assert.DoesNotContain(result.Notifications, note => note.Contains("class='name'"));
    }

    [Fact]
    public void NameCalls_FollowAcyclicReferencesAndCutCycles()
    {
        var db = new ObjectDatabase();
        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var badge = db.CreateObject("Badge", ObjectType.Thing, god.Id);
        var plaque = db.CreateObject("Plaque", ObjectType.Thing, god.Id);
        var other = db.CreateObject("Other", ObjectType.Thing, god.Id);
        badge.SetAttribute("NAMESTYLE", "~%1", god.Id);
        plaque.SetAttribute("NAMEFORMAT", "«[namestyle(" + badge.Id + ")]»", god.Id);

        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        var ctx = new EvaluationContext(executor: god.Id, enactor: god.Id);

        Assert.Equal("«~Badge»", evaluator.Evaluate("[nameformat(" + plaque.Id + ")]", ctx));

        badge.SetAttribute("NAMESTYLE", "~[namestyle(" + badge.Id + ")]", god.Id);
        Assert.Equal("~Badge", evaluator.Evaluate("[namestyle(" + badge.Id + ")]", ctx));

        badge.SetAttribute("NAMESTYLE", "[nameformat(" + plaque.Id + ")]", god.Id);
        plaque.SetAttribute("NAMEFORMAT", "[namestyle(" + badge.Id + ")]", god.Id);
        Assert.Equal("Badge", evaluator.Evaluate("[namestyle(" + badge.Id + ")]", ctx));

        badge.SetAttribute("NAMESTYLE", "A:[nameformat(" + other.Id + ")]", god.Id);
        other.SetAttribute("NAMEFORMAT", "B:[namestyle(" + badge.Id + ")]", god.Id);
        Assert.Equal("A:B:Badge", evaluator.Evaluate("[namestyle(" + badge.Id + ")]", ctx));
    }

    [Fact]
    public void NameStyle_KeepsTheOriginalEnactor()
    {
        var db = new ObjectDatabase();
        var room = db.CreateObject("Hall", ObjectType.Room, new Dbref(1));
        var looker = db.CreateObject("Ada", ObjectType.Player, new Dbref(1));
        looker.SetAttribute("NAMESTYLE", "%#/%!", looker.Id);
        room.SetAttribute("NAMEFORMAT", "[namestyle(" + looker.Id + ")]", looker.Id);

        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        var ctx = new EvaluationContext(executor: room.Id, enactor: looker.Id, caller: looker.Id, location: room.Id);

        string expected = looker.Id + "/" + looker.Id;
        Assert.Equal(expected, evaluator.Evaluate("[namestyle(" + looker.Id + ")]", ctx));
        Assert.Equal(expected, evaluator.Evaluate("[nameformat(" + room.Id + ")]", ctx));
    }
}
