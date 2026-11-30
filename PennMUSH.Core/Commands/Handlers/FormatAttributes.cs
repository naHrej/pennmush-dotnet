namespace PennMUSH.Core.Commands.Handlers;

using System;
using System.Collections.Generic;
using System.Threading;
using PennMUSH.Core.Communication.Channels;
using PennMUSH.Core.Database;
using PennMUSH.Core.Entities;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;

public static class FormatAttributes
{
    private static readonly AsyncLocal<HashSet<string>?> _activeFormatCalls = new();

    public static string? Evaluate(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject host,
        Dbref executor,
        Dbref enactor,
        string name,
        params string[] args)
        => Evaluate(db, evaluator, host, executor, enactor, name, null, args);

    public static string? Evaluate(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject host,
        Dbref executor,
        Dbref enactor,
        string name,
        CommandContext? command,
        params string[] args)
    {
        var attr = host.GetAttribute(name, db);
        if (attr == null)
            return null;

        if (evaluator == null)
        {
            string value = attr.Value ?? string.Empty;
            for (int i = 0; i < args.Length && i < 10; i++)
                value = value.Replace("%" + i, args[i] ?? string.Empty, StringComparison.Ordinal);
            return value;
        }

        var ctx = new EvaluationContext(
            host.Id,
            enactor,
            caller: executor,
            location: host.Location,
            args: args);
        if (command != null)
            ctx.UseCommand(command.PercentRaw, command.PercentEvaluated);
        return EvaluatePrepared(evaluator, host, name, attr.Value ?? string.Empty, ctx);
    }

    /// <summary>
    /// Evaluate an attribute as part of the current chain. %# stays the
    /// original enactor. %! becomes the object the attribute is on. %@ becomes
    /// the object that was executing when this call was made.
    /// </summary>
    public static string? EvaluateContinuing(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject host,
        EvaluationContext parent,
        string name,
        params string[] args)
    {
        var attr = host.GetAttribute(name, db);
        if (attr == null)
            return null;

        if (evaluator == null)
        {
            string value = attr.Value ?? string.Empty;
            for (int i = 0; i < args.Length && i < 10; i++)
                value = value.Replace("%" + i, args[i] ?? string.Empty, StringComparison.Ordinal);
            return value;
        }

        var ctx = parent.CreateChildContext(host.Id, parent.Executor, args) with { Location = host.Location };
        return EvaluatePrepared(evaluator, host, name, attr.Value ?? string.Empty, ctx);
    }

    private static string? EvaluatePrepared(
        ExpressionEvaluator evaluator,
        MUSHObject host,
        string name,
        string value,
        EvaluationContext ctx)
    {
        // Each (object, attribute) evaluation is a node. Calling nameformat()
        // or namestyle() walks an edge to that object's attribute. A repeat of
        // a node already on the stack is a cycle, so the call contributes
        // nothing and the caller keeps the name it already has.
        var active = _activeFormatCalls.Value;
        if (active == null)
        {
            active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _activeFormatCalls.Value = active;
        }

        string callKey = $"{host.Id}/{name}";
        if (!active.Add(callKey))
            return null;

        try
        {
            ctx.CurrentAttribute = $"{host.Id}/{name}";
            return evaluator.Evaluate(value, ctx);
        }
        finally
        {
            active.Remove(callKey);
        }
    }

    /// <summary>
    /// The name after NAMESTYLE. A missing or blank result leaves the plain name.
    /// </summary>
    public static string StyledName(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject host,
        Dbref executor,
        Dbref enactor,
        string plain,
        CommandContext? command = null)
    {
        string? styled = Evaluate(db, evaluator, host, executor, enactor, "NAMESTYLE", command, host.Id.ToString(), plain);
        return string.IsNullOrWhiteSpace(styled) ? plain : styled;
    }

    public static string StyledName(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject host,
        EvaluationContext parent,
        string plain)
    {
        string? styled = EvaluateContinuing(db, evaluator, host, parent, "NAMESTYLE", host.Id.ToString(), plain);
        return string.IsNullOrWhiteSpace(styled) ? plain : styled;
    }

    public static void DeliverChannel(
        CommandContext context,
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        ChannelBroadcastResult result,
        Dbref sender,
        string channelName,
        string message,
        string senderName,
        string title,
        string token,
        string noise,
        bool spoofable)
    {
        var targets = new List<Dbref>(result.Recipients);
        if (!targets.Contains(sender))
            targets.Insert(0, sender);

        foreach (var id in targets)
        {
            var listener = db.GetObject(id);
            string line = result.FormattedMessage;
            if (listener != null)
            {
                string? custom = Evaluate(
                    db,
                    evaluator,
                    listener,
                    listener.Id,
                    sender,
                    "CHATFORMAT",
                    token,
                    channelName,
                    message,
                    senderName,
                    title,
                    result.FormattedMessage,
                    "says",
                    noise);
                if (custom != null)
                {
                    if (string.IsNullOrEmpty(custom))
                        continue;
                    line = custom;
                }
            }

            if (id == context.Executor)
                context.Notify(line, sender, spoofable);
            else
                context.NotifyTarget(id, line, speaker: sender, spoofable: spoofable);
        }
    }

    public static string? MogrifySpeech(
        ObjectDatabase db,
        ExpressionEvaluator? evaluator,
        MUSHObject? speaker,
        string token,
        string spokenText,
        string roomDefault,
        string selfDefault)
    {
        if (speaker == null || !db.SpeechMogrifierId.IsValid)
            return null;

        var mogrifier = db.GetObject(db.SpeechMogrifierId);
        if (mogrifier == null)
            return null;

        string[] candidates = token switch
        {
            "\"" => ["MOGRIFYSAY", "MOGRIFY"],
            ";" => ["MOGRIFYSEMIPOSE", "MOGRIFYPOSE", "MOGRIFY"],
            _ => ["MOGRIFYPOSE", "MOGRIFY"]
        };

        string? attrName = null;
        foreach (string name in candidates)
        {
            if (mogrifier.GetAttribute(name, db) != null)
            {
                attrName = name;
                break;
            }
        }
        if (attrName == null)
            return null;

        return Evaluate(
            db,
            evaluator,
            mogrifier,
            speaker.Id,
            speaker.Id,
            attrName,
            token,
            speaker.Name,
            spokenText,
            roomDefault,
            selfDefault,
            speaker.Id.ToString(),
            speaker.Location.ToString());
    }
}
