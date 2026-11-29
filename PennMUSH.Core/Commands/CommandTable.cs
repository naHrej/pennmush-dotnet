namespace PennMUSH.Core.Commands;

using System;
using System.Collections.Generic;
using System.Linq;

public enum CommandLookupStatus
{
    NotFound,
    Found,
    Ambiguous,
    Reserved
}

public record CommandLookupResult(
    CommandLookupStatus Status,
    ICommandHandler? Handler = null,
    string? CanonicalName = null,
    string? MatchedName = null);

public class CommandTable
{
    private readonly Dictionary<string, (ICommandHandler Handler, string CanonicalName)> _exactCommands = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _reservedAliases = new(StringComparer.OrdinalIgnoreCase);

    public void Register(ICommandHandler handler, params string[] aliases)
    {
        string primary = handler.Name.ToLowerInvariant();
        _exactCommands[primary] = (handler, primary);

        foreach (var alias in aliases)
        {
            AddAlias(primary, alias);
        }
    }

    public bool AddAlias(string originalCommand, string alias)
    {
        string orig = originalCommand.ToLowerInvariant();
        string al = alias.ToLowerInvariant();

        if (!_exactCommands.TryGetValue(orig, out var entry))
        {
            return false;
        }

        _exactCommands[al] = (entry.Handler, entry.CanonicalName);
        return true;
    }

    public bool Unregister(string commandOrAlias)
    {
        string normalized = commandOrAlias.Trim().ToLowerInvariant();
        if (!_exactCommands.TryGetValue(normalized, out var entry))
        {
            return false;
        }

        if (string.Equals(entry.CanonicalName, normalized, StringComparison.OrdinalIgnoreCase))
        {
            var keysToRemove = _exactCommands
                .Where(kv => string.Equals(kv.Value.CanonicalName, normalized, StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Key)
                .ToList();

            foreach (var key in keysToRemove)
            {
                _exactCommands.Remove(key);
            }
        }
        else
        {
            _exactCommands.Remove(normalized);
        }

        return true;
    }

    public void ReserveAlias(string alias)
    {
        if (!string.IsNullOrWhiteSpace(alias))
        {
            _reservedAliases.Add(alias.Trim().ToLowerInvariant());
        }
    }

    public bool ContainsExact(string name) =>
        _exactCommands.ContainsKey(name.Trim().ToLowerInvariant());

    public int CountNames(string canonical) =>
        _exactCommands.Count(pair => pair.Value.CanonicalName.Equals(canonical, StringComparison.OrdinalIgnoreCase));

    public bool IsReserved(string alias)
    {
        return _reservedAliases.Contains(alias.Trim().ToLowerInvariant());
    }

    public IEnumerable<string> PrimaryNames =>
        _exactCommands
            .Where(pair => pair.Key.Equals(pair.Value.CanonicalName, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Key);

    public CommandLookupResult Lookup(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return new CommandLookupResult(CommandLookupStatus.NotFound);
        }

        string normalized = input.Trim().ToLowerInvariant();

        // 1. Reserved aliases (e.g. 'n', 's', 'e', 'w' for exits)
        if (IsReserved(normalized))
        {
            return new CommandLookupResult(CommandLookupStatus.Reserved, MatchedName: normalized);
        }

        // 2. Exact match only (registered commands and explicit code / alias.cnf aliases)
        if (_exactCommands.TryGetValue(normalized, out var exact))
        {
            return new CommandLookupResult(CommandLookupStatus.Found, exact.Handler, exact.CanonicalName, normalized);
        }

        return new CommandLookupResult(CommandLookupStatus.NotFound);
    }
}
