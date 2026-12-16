namespace PennMUSH.Core.Tests.Server;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using PennMUSH.Server.Engine;
using PennMUSH.Server.Session;

/// <summary>
/// Focused regression tests for the server/session correctness fixes:
/// serialized send path, close-rejected sends and byte accounting, QUIT going
/// through the shared unregister path, and the login-stage empty-input guard.
/// </summary>
public class ServerBugfixTests
{
    private static string TempDbPath(string prefix) =>
        Path.Combine(Path.GetTempPath(), $"{prefix}_{Guid.NewGuid():N}.db");

    [Fact]
    public async Task SendPaths_AllSerializeThroughTheSendLock()
    {
        // SendEnvelopeAsync and DeliverTextAsync (the _onSendLine paths) used to write
        // without acquiring _sendLock, so concurrent producers could interleave. Every
        // send must now run one at a time through the shared semaphore.
        int inFlight = 0;
        int maxInFlight = 0;
        var delivered = new List<string>();
        var conn = new MUSHConnection(async line =>
        {
            Interlocked.Increment(ref inFlight);
            if (inFlight > maxInFlight)
                maxInFlight = inFlight;
            delivered.Add(line);
            await Task.Delay(15);
            Interlocked.Decrement(ref inFlight);
        });

        var sends = new List<Task>();
        for (int i = 0; i < 6; i++)
            sends.Add(conn.SendLineAsync($"line {i}"));
        for (int i = 0; i < 6; i++)
            sends.Add(conn.SendEnvelopeAsync("ws.json", new { index = i }));
        await Task.WhenAll(sends);

        Assert.Equal(1, maxInFlight);
        Assert.Equal(12, delivered.Count);
    }

    [Fact]
    public async Task Close_RejectsFurtherSends_AndBytesSentCountsDeliveredBytesOnly()
    {
        var outputs = new List<string>();
        var conn = new MUSHConnection(line =>
        {
            outputs.Add(line);
            return Task.CompletedTask;
        });

        await conn.SendLineAsync("hello");
        Assert.Single(outputs);
        Assert.Equal(Encoding.UTF8.GetByteCount(outputs[0]), conn.BytesSent);

        conn.Close();
        conn.Close(); // Close must be idempotent.
        Assert.True(conn.IsClosed);

        await conn.SendLineAsync("ignored");
        await conn.SendEnvelopeAsync("ws.json", new { after = "close" });
        Assert.Single(outputs);                       // nothing delivered after close
        Assert.Equal(Encoding.UTF8.GetByteCount(outputs[0]), conn.BytesSent); // no phantom bytes
    }

    [Fact]
    public async Task Quit_UnregistersConnectionAndClearsConnectedState()
    {
        string dbPath = TempDbPath("server_bugfix_quit");
        try
        {
            var server = new MUSHServer(dbPath);
            try
            {
                var outputs = new List<string>();
                var conn = new MUSHConnection(line =>
                {
                    outputs.Add(line);
                    return Task.CompletedTask;
                });
                server.RegisterConnection(conn);

                await server.HandleInputAsync(conn, "create Quitter secret123");
                var playerId = conn.PlayerId;
                Assert.True(playerId.IsValid);
                Assert.True(server.Database.IsConnected(playerId));

                outputs.Clear();
                await server.HandleInputAsync(conn, "QUIT");

                Assert.Contains(outputs, o => o.Contains("Goodbye") || o.Contains("Thank you for visiting"));
                Assert.DoesNotContain(server.Connections, c => c.Id == conn.Id);
                Assert.True(conn.IsClosed);
                Assert.False(server.Database.IsConnected(playerId));

                // The read loop calls UnregisterConnection again in its finally block;
                // it must be a no-op, not a second disconnect.
                server.UnregisterConnection(conn);
                server.UnregisterConnection(conn);
            }
            finally
            {
                server.Stop();
            }
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }

    [Fact]
    public async Task Quit_AtLoginStage_UnregistersConnection()
    {
        string dbPath = TempDbPath("server_bugfix_quit_login");
        try
        {
            var server = new MUSHServer(dbPath);
            try
            {
                var outputs = new List<string>();
                var conn = new MUSHConnection(line =>
                {
                    outputs.Add(line);
                    return Task.CompletedTask;
                });
                server.RegisterConnection(conn);
                Assert.False(conn.PlayerId.IsValid);

                outputs.Clear();
                await server.HandleInputAsync(conn, "QUIT");

                Assert.Contains(outputs, o => o.Contains("Goodbye") || o.Contains("Thank you for visiting"));
                Assert.DoesNotContain(server.Connections, c => c.Id == conn.Id);
                Assert.True(conn.IsClosed);

                // Idempotent: the transport's finally block may unregister again.
                server.UnregisterConnection(conn);
            }
            finally
            {
                server.Stop();
            }
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }

    [Fact]
    public async Task HandleLoginAsync_EmptyOrWhitespaceInput_DoesNotThrow()
    {
        // Split(..., RemoveEmptyEntries) on a blank line yields an empty array; the
        // old parts[0] index threw IndexOutOfRangeException. HandleLoginAsync is
        // private and the blank-line state is not reachable through the public input
        // guards, so exercise it directly.
        string dbPath = TempDbPath("server_bugfix_login");
        try
        {
            var server = new MUSHServer(dbPath);
            try
            {
                var outputs = new List<string>();
                var conn = new MUSHConnection(line =>
                {
                    outputs.Add(line);
                    return Task.CompletedTask;
                });

                var method = typeof(MUSHServer).GetMethod(
                    "HandleLoginAsync",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(method);

                foreach (string input in new[] { "", "   " })
                {
                    outputs.Clear();
                    var task = (Task)method!.Invoke(server, new object[] { conn, input, CancellationToken.None })!;
                    await task; // Must not surface IndexOutOfRangeException.
                    Assert.Contains(outputs, o => o.Contains("Valid login commands"));
                }
            }
            finally
            {
                server.Stop();
            }
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }
}