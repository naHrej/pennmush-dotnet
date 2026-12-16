namespace PennMUSH.Core.Tests.Database;

using System.IO;
using Xunit;
using PennMUSH.Core.Database;
using PennMUSH.Core.Locks;
using PennMUSH.Core.Types;

/// <summary>
/// Regression tests for two FlatfileStore correctness bugs:
///  1. Lock keys were serialized with the default record ToString() of LockNode
///     instead of LockNode.Unparse(), corrupting locks on every Save→Load round-trip.
///  2. A malformed object header line caused Load to desynchronize, misreading the
///     broken object's body as new records.
/// </summary>
public class FlatfileStoreBugfixTests
{
    [Fact]
    public void FlatfileStore_SaveAndReload_RoundTripsLocks()
    {
        var originalDb = new ObjectDatabase();
        var god = WorldBootstrapper.GenerateBaseWorld(originalDb);

        var door = originalDb.CreateObject("Locked Door", ObjectType.Thing, god.Id);
        door.Location = new Dbref(0);
        door.SetLock(LockType.Use, new DbrefLockNode(new Dbref(5)), god.Id);
        door.SetLock(LockType.Enter,
            new OrLockNode(new DbrefLockNode(new Dbref(2)), new NotLockNode(new DbrefLockNode(new Dbref(3)))),
            god.Id);

        var sw = new StringWriter();
        FlatfileStore.Save(originalDb, sw);
        string dump = sw.ToString();

        // Locks must be written as _<type>|<unparsed key>, never as the default
        // record ToString() ("LockNode { ... }").
        Assert.Contains("_Use|#5", dump);
        Assert.Contains("_Enter|#2|!#3", dump);
        Assert.DoesNotContain("LockNode", dump);

        var reloadedDb = new ObjectDatabase();
        using var sr = new StringReader(dump);
        FlatfileStore.Load(reloadedDb, sr);

        var reloadedDoor = reloadedDb.GetObject(door.Id);
        Assert.NotNull(reloadedDoor);

        // Use lock: simple dbref key round-trips to a DbrefLockNode with the same target.
        var useLock = reloadedDoor.GetLock(LockType.Use);
        Assert.NotNull(useLock);
        var useNode = Assert.IsType<DbrefLockNode>(useLock.Key);
        Assert.Equal(new Dbref(5), useNode.Target);
        Assert.True(useNode.Evaluate(new Dbref(5), door.Id, reloadedDb));
        Assert.False(useNode.Evaluate(new Dbref(6), door.Id, reloadedDb));

        // Enter lock: compound expression (including a key containing '|') round-trips.
        var enterLock = reloadedDoor.GetLock(LockType.Enter);
        Assert.NotNull(enterLock);
        var orNode = Assert.IsType<OrLockNode>(enterLock.Key);
        var leftNode = Assert.IsType<DbrefLockNode>(orNode.Left);
        Assert.Equal(new Dbref(2), leftNode.Target);
        var notNode = Assert.IsType<NotLockNode>(orNode.Right);
        var innerNode = Assert.IsType<DbrefLockNode>(notNode.Child);
        Assert.Equal(new Dbref(3), innerNode.Target);
        Assert.True(orNode.Evaluate(new Dbref(2), door.Id, reloadedDb));
        Assert.False(orNode.Evaluate(new Dbref(3), door.Id, reloadedDb));
    }

    [Fact]
    public void FlatfileStore_Load_MalformedHeader_SkipsBrokenRecordAndLoadsValidObjects()
    {
        // The malformed record's body even contains a header-looking line ("#5"):
        // without the fix the parser desynchronizes and misreads it as a new record.
        const string dump = """
            +V5
            +flags WIZARD ROYALTY
            ~3
            #oops
            Broken Record
            -1
            -1
            -1
            -1
            -1
            -1
            1
            0
            2
            #5
            stray header-looking line
            <
            #1
            One
            0
            -1
            -1
            -1
            -1
            1
            1
            0
            8
            WIZARD
            CONNECT
            ]DESCRIBE^1^0
            "You see Number One."
            <
            #2
            Room Zero
            -1
            -1
            -1
            -1
            -1
            1
            1
            0
            1


            <
            ***END OF DUMP***
            """;

        var db = new ObjectDatabase();
        using var reader = new StringReader(dump);
        FlatfileStore.Load(db, reader);

        Assert.Equal(3, db.Count);

        // #0 was never loaded, so it is gap-filled as garbage — not a corrupted record.
        Assert.Equal(ObjectType.Garbage, db.GetObject(new Dbref(0))?.Type);

        var one = db.GetObject(new Dbref(1));
        Assert.NotNull(one);
        Assert.Equal("One", one.Name);
        Assert.Equal(ObjectType.Player, one.Type);
        Assert.Contains("WIZARD", one.Flags);
        Assert.Equal("You see Number One.", one.GetAttribute("DESCRIBE")?.Value);

        var roomZero = db.GetObject(new Dbref(2));
        Assert.NotNull(roomZero);
        Assert.Equal("Room Zero", roomZero.Name);
        Assert.Equal(ObjectType.Room, roomZero.Type);
    }

    [Fact]
    public void FlatfileStore_Load_MalformedHeaderWithoutTerminator_StopsAtEof()
    {
        // Bounded safety: a malformed record whose '<' terminator is missing (truncated
        // file) must not hang or throw — Load simply stops at EOF.
        const string dump = """
            +V5
            ~1
            #oops
            Truncated Record
            -1
            -1
            """;

        var db = new ObjectDatabase();
        using var reader = new StringReader(dump);
        FlatfileStore.Load(db, reader);

        Assert.Equal(1, db.Count);
        Assert.Equal(ObjectType.Garbage, db.GetObject(new Dbref(0))?.Type);
    }
}