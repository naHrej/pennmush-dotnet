namespace PennMUSH.Core.Tests.Server;

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using PennMUSH.Server.Engine;
using PennMUSH.Server.Session;

public class HtmlLookWireTests
{
    [Fact]
    public async Task HtmlConnectionReceivesOneSectionAndTelnetReceivesLines()
    {
        string path = Path.Combine(Path.GetTempPath(), "look-" + Guid.NewGuid().ToString("N") + ".db");
        var server = new MUSHServer(path) { AutosaveEnabled = false };
        var htmlLines = new List<string>();
        var telnetLines = new List<string>();
        try
        {
            var html = new MUSHConnection(line =>
            {
                htmlLines.Add(line);
                return Task.CompletedTask;
            });
            html.Capabilities.SupportsHtml = true;
            var telnet = new MUSHConnection(line =>
            {
                telnetLines.Add(line);
                return Task.CompletedTask;
            });
            server.RegisterConnection(html);
            await server.HandleInputAsync(html, "co One");

            telnet.PlayerId = html.PlayerId;
            server.RegisterConnection(telnet);
            int htmlMark = htmlLines.Count;
            int telnetMark = telnetLines.Count;

            await server.HandleInputAsync(html, "look");

            string? section = null;
            foreach (string line in htmlLines.Skip(htmlMark))
            {
                if (line.StartsWith("<section class=\"ROOM\"", StringComparison.Ordinal))
                    section = line;
            }
            Assert.NotNull(section);
            Assert.StartsWith("<section class=\"ROOM\">", section);
            Assert.Contains("<div class='name'>Room Zero</div>", section);
            Assert.Contains("<div class='description'>You are in Room Zero.</div>", section);
            Assert.DoesNotContain("pre-wrap", section);

            var plain = telnetLines.Skip(telnetMark).ToList();
            Assert.DoesNotContain(plain, line => line.Contains("<section") || line.Contains("<div"));
            Assert.Contains(plain, line => line.Contains("Room Zero"));
            Assert.Contains(plain, line => line.Contains("You are in Room Zero."));
        }
        finally
        {
            server.Stop();
            SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string file = path + suffix;
                if (File.Exists(file))
                {
                    try { File.Delete(file); } catch { }
                }
            }
        }
    }

    [Fact]
    public async Task SectionComposerDoesNotWrapTheLookInADiv()
    {
        var lines = new List<string>();
        var conn = new MUSHConnection(line =>
        {
            lines.Add(line);
            return Task.CompletedTask;
        });
        conn.Capabilities.SupportsHtml = true;

        await conn.SendSectionAsync("ZONE", "Beacon\n<table>\n<tr><td>a</td></tr>\n</table>");

        string wire = Assert.Single(lines);
        Assert.StartsWith("<section class=\"ZONE\">", wire);
        Assert.Contains("Beacon<table><tr><td>a</td></tr></table>", wire);
        Assert.EndsWith("</section>\r\n", wire);
        Assert.DoesNotContain("pre-wrap", wire);
        Assert.DoesNotContain("<div", wire);
        Assert.DoesNotContain("<br", wire);
    }
}
