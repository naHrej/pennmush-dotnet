namespace PennMUSH.Core.Tests.MUSHcode;

using PennMUSH.Core.Database;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Protocol;
using PennMUSH.Core.Types;
using Xunit;

public class DisplayNameTests
{
    [Fact]
    public void DisplayName_ShowsTheDbrefWhenTheViewerControlsIt()
    {
        var db = new ObjectDatabase();
        var bea = db.CreateObject("Bea", ObjectType.Player, Dbref.Nothing);
        bea.Owner = bea.Id;
        var hall = db.CreateObject("Hall", ObjectType.Room, bea.Id);
        var ada = db.CreateObject("Ada", ObjectType.Player, Dbref.Nothing);
        ada.Owner = ada.Id;
        var helm = db.CreateObject("Helm", ObjectType.Thing, ada.Id);
        helm.SetAttribute("NAMESTYLE", "~%1", ada.Id);
        db.MoveObject(bea.Id, hall.Id);
        db.MoveObject(ada.Id, hall.Id);
        db.MoveObject(helm.Id, hall.Id);

        var registry = new FunctionRegistry(db);
        var evaluator = new ExpressionEvaluator(registry.Dispatch, db);
        registry.Evaluator = evaluator;

        string Mark(string raw) => WebSocketMarkup.Render(raw, isWebSocket: false).Text;
        string Html(string raw) => WebSocketMarkup.Render(raw, isWebSocket: true).Text;
        string gray = "~Helm<span style='color:gray'>(" + helm.Id + "T)</span>";

        var asBea = new EvaluationContext(bea.Id, bea.Id);
        string unseenOwner = evaluator.Evaluate("[displayname(Helm)]", asBea);
        Assert.Equal("~Helm", unseenOwner);
        Assert.Equal("~Helm", Html(unseenOwner));

        var asAda = new EvaluationContext(ada.Id, ada.Id);
        string owned = evaluator.Evaluate("[displayname(Hel)]", asAda);
        Assert.Equal("~Helm(" + helm.Id + "T)", Mark(owned));
        Assert.Equal(gray, Html(owned));

        string byDbref = evaluator.Evaluate("[displayname(" + helm.Id + ")]", asAda);
        Assert.Equal("~Helm(" + helm.Id + "T)", Mark(byDbref));

        var adaActsForBea = new EvaluationContext(executor: ada.Id, enactor: bea.Id);
        Assert.Equal("~Helm", evaluator.Evaluate("[displayname(Helm)]", adaActsForBea));

        var beaActsForAda = new EvaluationContext(executor: bea.Id, enactor: ada.Id);
        string forAda = evaluator.Evaluate("[displayname(Helm)]", beaActsForAda);
        Assert.Equal("~Helm(" + helm.Id + "T)", Mark(forAda));

        string shownToAda = evaluator.Evaluate("[displayname(Helm, " + ada.Id + ")]", asBea);
        Assert.Equal("~Helm(" + helm.Id + "T)", Mark(shownToAda));
        string shownToBea = evaluator.Evaluate("[displayname(Helm, Bea)]", asAda);
        Assert.Equal("~Helm", shownToBea);

        var elsewhere = db.CreateObject("Elsewhere", ObjectType.Room, bea.Id);
        db.MoveObject(bea.Id, elsewhere.Id);
        Assert.Equal("#-1", evaluator.Evaluate("[displayname(Helm)]", asBea));
        Assert.Equal("~Helm", Mark(evaluator.Evaluate("[displayname(" + helm.Id + ")]", asBea)));

        db.MoveObject(helm.Id, bea.Id);
        Assert.Equal("~Helm", evaluator.Evaluate("[displayname(Helm)]", asBea));

        var other = db.CreateObject("Helm", ObjectType.Thing, ada.Id);
        db.MoveObject(bea.Id, hall.Id);
        db.MoveObject(helm.Id, hall.Id);
        db.MoveObject(other.Id, hall.Id);
        Assert.Equal("#-2", evaluator.Evaluate("[displayname(Helm)]", asAda));

        var nav = db.CreateObject("Nav", ObjectType.Thing, bea.Id);
        db.MoveObject(nav.Id, bea.Id);
        Assert.Equal("#-1", evaluator.Evaluate("[displayname(Nav)]", asAda));
        Assert.Equal("Nav(" + nav.Id + "T)", Mark(evaluator.Evaluate("[displayname(Nav, Bea)]", asAda)));

        var bridge = db.CreateObject("Bridge", ObjectType.Room, ada.Id);
        db.MoveObject(ada.Id, bridge.Id);
        Assert.Equal("#-1", evaluator.Evaluate("[displayname(Helm)]", asAda));
        Assert.Equal("#-1", evaluator.Evaluate("[displayname(Helm, Bea)]", asAda));

        ada.AddPower("See_All");
        Assert.Equal("#-2", evaluator.Evaluate("[displayname(Helm, Bea)]", asAda));
        Assert.Equal("Nav(" + nav.Id + "T)", Mark(evaluator.Evaluate("[displayname(Nav, " + bea.Id + ")]", asAda)));
    }
}
