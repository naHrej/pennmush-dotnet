namespace PennMUSH.Core.Tests.MUSHcode;

using System;
using System.Linq;
using Xunit;
using PennMUSH.Core.Attributes;
using PennMUSH.Core.Database;
using PennMUSH.Core.Entities;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;

/// <summary>
/// Regression tests for the MUSHcode bug-fix batch:
///  - visibility gates on the db-ref reporting functions (con/exits/parent/lparent/
///    zone/lzone/flags/lflags/powers/rloc/room/where/home),
///  - thread-safe randomness (Random.Shared) for scramble/shuffle,
///  - ORDINAL() spelling for the tens and compound forms,
///  - recursion-cycle guard on eval() of self-referencing attributes.
/// Fixture idiom mirrors Pr3PermissionsAndGatingTests / SpatialAndTraversalTests.
/// </summary>
public class MushcodeBugfixTests
{
    private readonly ObjectDatabase _db;
    private readonly FunctionRegistry _registry;
    private readonly ExpressionEvaluator _evaluator;
    private readonly EvaluationContext _wizCtx;
    private readonly EvaluationContext _mortalCtx;
    private readonly EvaluationContext _visitorCtx;
    private readonly MUSHObject _wiz;
    private readonly MUSHObject _lobby;
    private readonly MUSHObject _cellar;
    private readonly MUSHObject _mortal;
    private readonly MUSHObject _vault;
    private readonly MUSHObject _dest;
    private readonly MUSHObject _gate;
    private readonly MUSHObject _box;
    private readonly MUSHObject _archetype;
    private readonly MUSHObject _zoneObj;
    private readonly MUSHObject _visitor;

    public MushcodeBugfixTests()
    {
        _db = new ObjectDatabase();
        _wiz = _db.CreateObject("Wizard", ObjectType.Player, Dbref.Nothing);        // #0
        _wiz.Owner = _wiz.Id;
        _wiz.AddFlag("WIZARD");

        _lobby = _db.CreateObject("Lobby", ObjectType.Room, _wiz.Id);               // #1
        _db.MoveObject(_wiz.Id, _lobby.Id);

        _cellar = _db.CreateObject("Cellar", ObjectType.Room, _wiz.Id);             // #2
        _mortal = _db.CreateObject("Mortal", ObjectType.Player, Dbref.Nothing);     // #3
        _mortal.Owner = _mortal.Id;
        _db.MoveObject(_mortal.Id, _cellar.Id);

        _vault = _db.CreateObject("Vault", ObjectType.Room, _wiz.Id);               // #4
        _dest = _db.CreateObject("Destination", ObjectType.Room, _wiz.Id);          // #5
        _gate = _db.CreateObject("Gate", ObjectType.Exit, _wiz.Id);                 // #6
        _db.AttachExit(_vault.Id, _gate.Id);
        _db.LinkExit(_gate.Id, _dest.Id);

        // Wizard-owned thing, no VISUAL/FINDABLE flags: an ordinary player in another
        // room may neither examine nor locate it.
        _box = _db.CreateObject("Secret Box", ObjectType.Thing, _wiz.Id);           // #7

        _archetype = _db.CreateObject("Archetype", ObjectType.Thing, _wiz.Id);      // #8

        _zoneObj = _db.CreateObject("ZoneObj", ObjectType.Thing, _wiz.Id);          // #9

        // Ordinary player standing inside the vault: exercises the "looker is
        // physically inside the target" bypass of the con()/exits() gate.
        _visitor = _db.CreateObject("Visitor", ObjectType.Player, Dbref.Nothing);   // #10
        _visitor.Owner = _visitor.Id;

        // Wiring order matters for con(): MoveObject prepends to the Contents chain
        // and con() reports the chain head, so the visitor moves in first and the
        // box last, leaving the box (#7) as the deterministic head.
        _db.MoveObject(_visitor.Id, _vault.Id);
        _db.MoveObject(_box.Id, _vault.Id);
        _box.Home = _lobby.Id;
        _box.AddFlag("ZZTEST");            // unknown flag -> stored verbatim (uppercase)
        _box.AddPower("ZZTESTPOWER");      // unknown power -> stored verbatim
        _box.SetParents(new[] { _archetype.Id }, _db);
        _vault.Zone = _zoneObj.Id;

        _registry = new FunctionRegistry(_db);
        _evaluator = new ExpressionEvaluator(_registry.Dispatch, _registry.Database);
        _registry.Evaluator = _evaluator;

        _wizCtx = new EvaluationContext(_wiz.Id, _wiz.Id, _wiz.Id, _lobby.Id);
        _mortalCtx = new EvaluationContext(_mortal.Id, _mortal.Id, _mortal.Id, _cellar.Id);
        _visitorCtx = new EvaluationContext(_visitor.Id, _visitor.Id, _visitor.Id, _vault.Id);
    }

    // ---------- ORDINAL ----------

    [Fact]
    public void Ordinal_TensAndCompoundForms_SpellCorrectly()
    {
        Assert.Equal("zeroth", _evaluator.Evaluate("[ordinal(0)]", _wizCtx));
        Assert.Equal("fifth", _evaluator.Evaluate("[ordinal(5)]", _wizCtx));
        Assert.Equal("twelfth", _evaluator.Evaluate("[ordinal(12)]", _wizCtx));
        Assert.Equal("twentieth", _evaluator.Evaluate("[ordinal(20)]", _wizCtx));
        Assert.Equal("twenty-first", _evaluator.Evaluate("[ordinal(21)]", _wizCtx));
        Assert.Equal("twenty-second", _evaluator.Evaluate("[ordinal(22)]", _wizCtx));
        Assert.Equal("thirtieth", _evaluator.Evaluate("[ordinal(30)]", _wizCtx));
        Assert.Equal("fortieth", _evaluator.Evaluate("[ordinal(40)]", _wizCtx));
        Assert.Equal("fiftieth", _evaluator.Evaluate("[ordinal(50)]", _wizCtx));
        Assert.Equal("sixtieth", _evaluator.Evaluate("[ordinal(60)]", _wizCtx));
        Assert.Equal("seventieth", _evaluator.Evaluate("[ordinal(70)]", _wizCtx));
        Assert.Equal("eightieth", _evaluator.Evaluate("[ordinal(80)]", _wizCtx));
        Assert.Equal("ninetieth", _evaluator.Evaluate("[ordinal(90)]", _wizCtx));
        Assert.Equal("one hundredth", _evaluator.Evaluate("[ordinal(100)]", _wizCtx));
    }

    // ---------- Visibility gates ----------

    [Fact]
    public void ExamineFamilyGates_SuppressForUnauthorizedLooker()
    {
        // Mortal owns none of the targets, lacks see-all powers, and the targets
        // carry no VISUAL flag, so every CanExamine-based query must be suppressed.
        Assert.Equal("#-1", _evaluator.Evaluate($"[con({_vault.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[exits({_vault.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[parent({_box.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[lparent({_box.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[zone({_vault.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[lzone({_vault.Id})]", _mortalCtx));
        Assert.Equal(string.Empty, _evaluator.Evaluate($"[flags({_box.Id})]", _mortalCtx));
        Assert.Equal(string.Empty, _evaluator.Evaluate($"[lflags({_box.Id})]", _mortalCtx));
        Assert.Equal(string.Empty, _evaluator.Evaluate($"[powers({_box.Id})]", _mortalCtx));
    }

    [Fact]
    public void LocateFamilyGates_SuppressForUnauthorizedLooker()
    {
        // Same mortal, same targets: CanLocate fails (not owned, not nearby, not
        // VISUAL/FINDABLE), so location reporting must return #-1.
        Assert.Equal("#-1", _evaluator.Evaluate($"[rloc({_box.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[room({_box.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[where({_box.Id})]", _mortalCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[home({_box.Id})]", _mortalCtx));
    }

    [Fact]
    public void GatedFunctions_ReturnRealValuesForOwnerLooker()
    {
        // The wizard owns every target, so the gates must not suppress anything.
        Assert.Equal(_box.Id.ToString(), _evaluator.Evaluate($"[con({_vault.Id})]", _wizCtx));
        Assert.Equal(_gate.Id.ToString(), _evaluator.Evaluate($"[exits({_vault.Id})]", _wizCtx));
        Assert.Equal(_archetype.Id.ToString(), _evaluator.Evaluate($"[parent({_box.Id})]", _wizCtx));
        Assert.Equal(_archetype.Id.ToString(), _evaluator.Evaluate($"[lparent({_box.Id})]", _wizCtx));
        Assert.Equal(_zoneObj.Id.ToString(), _evaluator.Evaluate($"[zone({_vault.Id})]", _wizCtx));
        Assert.Equal(_zoneObj.Id.ToString(), _evaluator.Evaluate($"[lzone({_vault.Id})]", _wizCtx));
        Assert.Equal("T", _evaluator.Evaluate($"[flags({_box.Id})]", _wizCtx));
        Assert.Equal("ZZTEST", _evaluator.Evaluate($"[lflags({_box.Id})]", _wizCtx));
        Assert.Equal("ZZTESTPOWER", _evaluator.Evaluate($"[powers({_box.Id})]", _wizCtx));
        Assert.Equal(_vault.Id.ToString(), _evaluator.Evaluate($"[rloc({_box.Id})]", _wizCtx));
        Assert.Equal(_vault.Id.ToString(), _evaluator.Evaluate($"[room({_box.Id})]", _wizCtx));
        Assert.Equal(_vault.Id.ToString(), _evaluator.Evaluate($"[where({_box.Id})]", _wizCtx));
        Assert.Equal(_lobby.Id.ToString(), _evaluator.Evaluate($"[home({_box.Id})]", _wizCtx));
    }

    [Fact]
    public void ExamineGate_AllowsLookersPhysicallyInsideTheTarget()
    {
        // The visitor stands inside the vault, so the "looker is inside the
        // container" bypass of the con()/exits() gate must still apply...
        Assert.Equal(_box.Id.ToString(), _evaluator.Evaluate($"[con({_vault.Id})]", _visitorCtx));
        Assert.Equal(_gate.Id.ToString(), _evaluator.Evaluate($"[exits({_vault.Id})]", _visitorCtx));
        // ...while room() succeeds because IsNearby (shared location) passes...
        Assert.Equal(_vault.Id.ToString(), _evaluator.Evaluate($"[room({_box.Id})]", _visitorCtx));
        // ...but examining the box itself remains suppressed for the visitor.
        Assert.Equal(string.Empty, _evaluator.Evaluate($"[flags({_box.Id})]", _visitorCtx));
        Assert.Equal("#-1", _evaluator.Evaluate($"[parent({_box.Id})]", _visitorCtx));
    }

    [Fact]
    public void FlagsAttributeBranch_SuppressesFlagsOfUnreadableAttributes()
    {
        // The attribute's flag letters are gated by attribute-read permission:
        // the wizard (see-all) sees the Safe flag letter, while a mortal who
        // cannot read the attribute gets nothing back.
        _box.SetAttribute("HEAVY", "anvils only", _wiz.Id, AttributeFlags.Safe);
        string query = $"[flags(#{_box.Id.Value}/HEAVY)]";
        Assert.Equal("S", _evaluator.Evaluate(query, _wizCtx));
        Assert.Equal(string.Empty, _evaluator.Evaluate(query, _mortalCtx));
    }

    // ---------- Recursion guard ----------

    [Fact]
    public void Eval_SelfReferencingAttribute_ReturnsCycleError()
    {
        // SELFREF evaluates itself; the second entry hits the call-trail guard and
        // must yield the cycle error instead of recursing forever.
        _box.SetAttribute("SELFREF", $"[eval(#{_box.Id.Value},SELFREF)]", _wiz.Id);
        Assert.Equal("#-1 RECURSION CYCLE DETECTED",
            _evaluator.Evaluate($"[eval({_box.Id},SELFREF)]", _wizCtx));
    }

    // ---------- Thread-safe randomness ----------

    [Fact]
    public void Scramble_ProducesPermutationOfInput()
    {
        // Random.Shared must not alter the multiset of characters; repeated runs
        // without fixed seeds exercise the swap loop.
        const string input = "Mississippi";
        var expected = input.OrderBy(c => c).ToArray();
        for (int attempt = 0; attempt < 25; attempt++)
        {
            string result = _evaluator.Evaluate($"[scramble({input})]", _wizCtx);
            Assert.Equal(input.Length, result.Length);
            Assert.Equal(expected, result.OrderBy(c => c).ToArray());
        }
    }

    [Fact]
    public void Shuffle_PreservesElementMultiset()
    {
        // Fisher-Yates via Random.Shared must preserve the element multiset.
        const string input = "alpha beta gamma delta epsilon";
        var expected = input.Split(' ').OrderBy(s => s, StringComparer.Ordinal).ToArray();
        for (int attempt = 0; attempt < 25; attempt++)
        {
            string result = _evaluator.Evaluate($"[shuffle({input})]", _wizCtx);
            var actual = result.Split(' ').OrderBy(s => s, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, actual);
        }
    }
}