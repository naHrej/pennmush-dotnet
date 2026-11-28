namespace PennMUSH.Core.Tests.Database;

using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;

public class NameAliasTests
{
    [Fact]
    public void NameShowsTheTextBeforeTheFirstSemicolonForRoomsAndThings()
    {
        var db = new ObjectDatabase();
        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        var ctx = new EvaluationContext(god.Id, god.Id);

        var room = db.CreateObject("Bridge;IKV Riskadh;D-10 Battlecruiser", ObjectType.Room, god.Id);
        var thing = db.CreateObject("sword;blade;weapon", ObjectType.Thing, god.Id);
        var player = db.CreateObject("Ada;A", ObjectType.Player, god.Id);

        Assert.Equal("Bridge", evaluator.Evaluate($"[name({room.Id})]", ctx));
        Assert.Equal("Bridge;IKV Riskadh;D-10 Battlecruiser", evaluator.Evaluate($"[fullname({room.Id})]", ctx));
        Assert.Equal("sword", evaluator.Evaluate($"[name({thing.Id})]", ctx));
        Assert.Equal("sword;blade;weapon", evaluator.Evaluate($"[fullname({thing.Id})]", ctx));
        Assert.Equal("Ada;A", evaluator.Evaluate($"[name({player.Id})]", ctx));
    }

    [Fact]
    public void ThingAliasesComeFromTheNameAndFromAlias()
    {
        var db = new ObjectDatabase();
        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var room = db.CreateObject("Bridge;IKV Riskadh", ObjectType.Room, god.Id);
        db.MoveObject(god.Id, room.Id);
        var sword = db.CreateObject("sword;blade;weapon", ObjectType.Thing, god.Id);
        db.MoveObject(sword.Id, room.Id);
        sword.SetAttribute("ALIAS", "katana;longsword", god.Id);
        var other = db.CreateObject("Riskadh", ObjectType.Thing, god.Id);
        db.MoveObject(other.Id, room.Id);

        Assert.Equal(sword.Id, db.FindInContents(room.Id, "blade")!.Id);
        Assert.Equal(sword.Id, db.FindInContents(room.Id, "WEAPON")!.Id);
        Assert.Equal(sword.Id, db.FindInContents(room.Id, "katana")!.Id);
        Assert.Equal(other.Id, db.FindInContents(room.Id, "Riskadh")!.Id);
        Assert.Equal(room.Id, db.MatchObject(god.Id, "Bridge")!.Id);
        Assert.Null(db.MatchObject(god.Id, "IKV"));
    }

    [Fact]
    public void ALiteralExitAliasMatchesWhenNothingEvaluatesIt()
    {
        var db = new ObjectDatabase();
        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var room = db.CreateObject("Limbo", ObjectType.Room, god.Id);
        var north = db.CreateObject("North", ObjectType.Exit, god.Id);
        db.AttachExit(room.Id, north.Id);
        north.SetAttribute("ALIAS", "N", god.Id);

        Assert.Equal(north.Id, db.FindExit(room.Id, "n")!.Id);
    }

    [Fact]
    public void ExitAliasIsEvaluatedAsTheExitBeforeItIsMatched()
    {
        var db = new ObjectDatabase();
        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;
        db.ExitAliasEvaluator = evaluator;

        var god = db.CreateObject("One", ObjectType.Player, new Dbref(1));
        var room = db.CreateObject("Limbo", ObjectType.Room, god.Id);
        var yard = db.CreateObject("Yard", ObjectType.Room, god.Id);
        var north = db.CreateObject("North", ObjectType.Exit, god.Id);
        db.AttachExit(room.Id, north.Id);
        db.LinkExit(north.Id, yard.Id);
        north.SetAttribute("ALIAS", "[if(hasattr(me,OPEN),Out;o,N)]", god.Id);

        Assert.Equal(north.Id, db.FindExit(room.Id, "North")!.Id);
        Assert.Equal(north.Id, db.FindExit(room.Id, "n")!.Id);
        Assert.Null(db.FindExit(room.Id, "Out"));
        Assert.Null(db.FindExit(room.Id, "[if(hasattr(me,OPEN),Out;o,N)]"));

        north.SetAttribute("OPEN", "yes", god.Id);
        Assert.Equal(north.Id, db.FindExit(room.Id, "Out")!.Id);
        Assert.Equal(north.Id, db.FindExit(room.Id, "o")!.Id);
        Assert.Null(db.FindExit(room.Id, "n"));
    }
}
