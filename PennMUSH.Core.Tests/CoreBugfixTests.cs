namespace PennMUSH.Core.Tests;

using PennMUSH.Core.Attributes;
using PennMUSH.Core.Commands;
using PennMUSH.Core.Commands.Handlers;
using PennMUSH.Core.Database;
using PennMUSH.Core.Flags;
using PennMUSH.Core.Types;
using Xunit;

/// <summary>
/// Focused regression tests for correctness bugs fixed outside the
/// refactoring plan: SetAttribute flag stripping, @flag/rename name
/// validation, and related write-path guarantees.
/// </summary>
// Shares the process-wide FlagTable with FlagRenameTests and
// FlagCommandTests, so these classes must run serially, not in parallel.
[Collection("FlagTable")]
public class CoreBugfixTests
{
    // ---------- (a) SetAttribute preserves existing flags on update ----------

    [Fact]
    public void SetAttribute_UpdateWithDefaultFlags_PreservesExistingFlags()
    {
        var db = new ObjectDatabase();
        var owner = new Dbref(1);
        var obj = db.CreateObject("Obj", ObjectType.Thing, owner);

        obj.SetAttribute("GUARDED", "v1", owner,
            AttributeFlags.Private | AttributeFlags.NoCopy | AttributeFlags.Visual);

        var err = obj.SetAttribute("GUARDED", "v2", owner); // caller passes default None

        Assert.Equal(AttributeErrorCode.Okay, err);
        var entry = obj.GetAttribute("GUARDED")!;
        Assert.Equal("v2", entry.Value);
        Assert.Equal(AttributeFlags.Private | AttributeFlags.NoCopy | AttributeFlags.Visual, entry.Flags);
    }

    [Fact]
    public void SetAttribute_UpdateWithWizardOverride_KeepsLockedFlag()
    {
        var db = new ObjectDatabase();
        var owner = new Dbref(1);
        var obj = db.CreateObject("Obj", ObjectType.Thing, owner);

        obj.SetAttribute("LOCKEDY", "v1", owner, AttributeFlags.Locked);

        // Plain update is rejected while Locked...
        Assert.Equal(AttributeErrorCode.Locked, obj.SetAttribute("LOCKEDY", "v2", owner));
        // ...and a wizard-override update changes the value without stripping Locked.
        Assert.Equal(AttributeErrorCode.Okay,
            obj.SetAttribute("LOCKEDY", "v2", owner, wizardOverride: true));
        Assert.Equal("v2", obj.GetAttribute("LOCKEDY")!.Value);
        Assert.Equal(AttributeFlags.Locked, obj.GetAttribute("LOCKEDY")!.Flags);
    }

    [Fact]
    public void SetAttribute_SafeAttribute_StaysSafe_AndCannotBeOverwritten()
    {
        var db = new ObjectDatabase();
        var owner = new Dbref(1);
        var obj = db.CreateObject("Obj", ObjectType.Thing, owner);

        obj.SetAttribute("SAFEY", "v1", owner, AttributeFlags.Safe);

        Assert.Equal(AttributeErrorCode.Safe,
            obj.SetAttribute("SAFEY", "v2", owner, wizardOverride: true));
        Assert.Equal("v1", obj.GetAttribute("SAFEY")!.Value);
        Assert.Equal(AttributeFlags.Safe, obj.GetAttribute("SAFEY")!.Flags);
    }

    [Fact]
    public void SetAttribute_NewAttribute_UsesCallerSuppliedFlags()
    {
        var db = new ObjectDatabase();
        var owner = new Dbref(1);
        var obj = db.CreateObject("Obj", ObjectType.Thing, owner);

        var err = obj.SetAttribute("BRANDNEW", "v1", owner, AttributeFlags.Quiet);

        Assert.Equal(AttributeErrorCode.Okay, err);
        Assert.Equal(AttributeFlags.Quiet, obj.GetAttribute("BRANDNEW")!.Flags);
    }

    // ---------- (b) @flag/rename validates the new name like @flag/add ----------

    [Fact]
    public void FlagRename_RejectsOneCharacterName_SameAsAdd()
    {
        var db = new ObjectDatabase();
        var god = WorldBootstrapper.GenerateBaseWorld(db);
        var dispatcher = new CommandDispatcher();
        dispatcher.Register(new FlagCommandHandler(), "@flag");

        // ADD rejects a one-character name...
        var add = dispatcher.Dispatch(god.Id, "@flag/add X=thing", db);
        Assert.Contains("Flag names must be longer than one character.", add.Notifications);

        // ...and RENAME must reject the same name with the same message.
        var rename = dispatcher.Dispatch(god.Id, "@flag/rename MYOPIC=X", db);
        Assert.Contains("Flag names must be longer than one character.", rename.Notifications);

        // Validation failed before any mutation: nothing changed in the flag table.
        Assert.NotNull(FlagTable.FindFlag("MYOPIC"));
        Assert.Null(FlagTable.FindFlag("X"));
    }

    [Fact]
    public void FlagRename_RejectsNameWithInvalidCharacters()
    {
        var db = new ObjectDatabase();
        var god = WorldBootstrapper.GenerateBaseWorld(db);
        var dispatcher = new CommandDispatcher();
        dispatcher.Register(new FlagCommandHandler(), "@flag");

        var rename = dispatcher.Dispatch(god.Id, "@flag/rename MYOPIC=BAD*NAME", db);
        Assert.Contains("That's not a valid flag name.", rename.Notifications);

        // The original flag is untouched.
        Assert.NotNull(FlagTable.FindFlag("MYOPIC"));
    }

    [Fact]
    public void FlagRename_RejectsNameWithSpaces()
    {
        var db = new ObjectDatabase();
        var god = WorldBootstrapper.GenerateBaseWorld(db);
        var dispatcher = new CommandDispatcher();
        dispatcher.Register(new FlagCommandHandler(), "@flag");

        var rename = dispatcher.Dispatch(god.Id, "@flag/rename MYOPIC=BAD NAME", db);
        Assert.Contains("Flag names may not contain spaces.", rename.Notifications);
        Assert.NotNull(FlagTable.FindFlag("MYOPIC"));
    }
}