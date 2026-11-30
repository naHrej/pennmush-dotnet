namespace PennMUSH.Core.Commands.Handlers;

using System;
using System.Collections.Generic;
using PennMUSH.Core.Database;
using PennMUSH.Core.Entities;
using PennMUSH.Core.Locks;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;

/// <summary>
/// Explicit is a typed look. Automatic is the look shown on connect and after arrival.
/// </summary>
public enum LookKind
{
    Explicit,
    Automatic
}

public class LookCommandHandler : ICommandHandler
{
    private readonly ExpressionEvaluator? _evaluator;
    private readonly Func<Dbref, bool>? _receivesHtml;
    private List<string>? _htmlParts;
    private List<string>? _plainParts;
    private string? _htmlClass;

    public string Name => "look";

    public LookCommandHandler(ExpressionEvaluator? evaluator = null, Func<Dbref, bool>? receivesHtml = null)
    {
        _evaluator = evaluator;
        _receivesHtml = receivesHtml;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        var viewer = db.GetObject(context.Executor);
        if (viewer == null)
            return false;

        if (string.IsNullOrWhiteSpace(context.Arguments))
        {
            if (!viewer.Location.IsValid)
            {
                context.Notify(Feedback.YouAreNowhere);
                return false;
            }

            var here = db.GetObject(viewer.Location);
            if (here == null)
            {
                context.Notify(Feedback.ICantSeeThatHere);
                return false;
            }

            ShowPlace(context, db, viewer, here, LookKind.Explicit);
            return true;
        }

        var target = db.MatchObject(context.Executor, context.Arguments);
        if (target == null)
        {
            context.Notify(Feedback.ICantSeeThatHere);
            return false;
        }

        if (target.Type == ObjectType.Room || target.Id == viewer.Location)
            ShowPlace(context, db, viewer, target, LookKind.Explicit);
        else
            ShowObject(context, db, viewer, target);

        return true;
    }

    /// <summary>
    /// Show the viewer's current location. Connect and movement use Automatic.
    /// </summary>
    public void ShowHere(CommandContext context, ObjectDatabase db, Dbref viewerId, LookKind kind)
    {
        var viewer = db.GetObject(viewerId);
        if (viewer == null || !viewer.Location.IsValid)
            return;

        var place = db.GetObject(viewer.Location);
        if (place == null)
            return;

        ShowPlace(context, db, viewer, place, kind);
    }

    private void ShowPlace(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject place, LookKind kind)
    {
        BeginHtmlLook(db, viewer, place);
        bool describe = kind == LookKind.Explicit || !viewer.HasFlag("TERSE");
        TellName(context, db, viewer, place);

        if (describe)
        {
            if (place.Type == ObjectType.Room)
            {
                TellDescription(context, db, viewer, place, "DESCRIBE", "DESCFORMAT", null);
                TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, "ODESCRIBE"));
            }
            else
            {
                var inside = EvalAttr(context, place, viewer, "IDESCRIBE");
                if (inside != null)
                {
                    TellDescription(context, db, viewer, place, "IDESCRIBE", "IDESCFORMAT", null);
                    TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, "OIDESCRIBE"));
                }
                else if (place.GetAttribute("IDESCFORMAT") != null)
                {
                    TellDescription(context, db, viewer, place, "DESCRIBE", "IDESCFORMAT", null);
                }
                else
                {
                    TellDescription(context, db, viewer, place, "DESCRIBE", "DESCFORMAT", null);
                    TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, "ODESCRIBE"));
                }
            }
        }

        if (place.Type == ObjectType.Room)
        {
            bool allowed = place.EvalLock(LockType.Basic, viewer.Id, db);
            if (kind == LookKind.Automatic && viewer.HasFlag("TERSE"))
            {
                TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, allowed ? "OSUCCESS" : "OFAILURE"));
            }
            else if (allowed)
            {
                TellWrapped(context, viewer.Id, EvalAttr(context, place, viewer, "SUCCESS"), "success");
                TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, "OSUCCESS"));
            }
            else
            {
                TellWrapped(context, viewer.Id, EvalAttr(context, place, viewer, "FAILURE"), "fail");
                TellOthers(context, place.Id, viewer.Id, EvalAttr(context, place, viewer, "OFAILURE"));
            }
        }

        ShowVisible(context, db, viewer, place, "Contents:", contents: true, formatName: "CONFORMAT");
        if (place.Type == ObjectType.Room)
            ShowVisible(context, db, viewer, place, "Obvious exits:", contents: false, formatName: "EXITFORMAT");
        EndHtmlLook(context);
    }

    private void ShowObject(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject target)
    {
        BeginHtmlLook(db, viewer, target);
        TellWrapped(context, viewer.Id, VisibleName(target), "name");
        TellDescription(context, db, viewer, target, "DESCRIBE", "DESCFORMAT", "You see nothing special.");
        TellOthers(context, target.Location, viewer.Id, EvalAttr(context, target, viewer, "ODESCRIBE"));

        if ((target.Type == ObjectType.Thing || target.Type == ObjectType.Player) && !target.HasFlag("OPAQUE"))
            ShowVisible(context, db, viewer, target, "Carrying:", contents: true, formatName: "CONFORMAT");
        EndHtmlLook(context);
    }

    private void BeginHtmlLook(ObjectDatabase db, MUSHObject viewer, MUSHObject target)
    {
        if (_receivesHtml?.Invoke(viewer.Id) != true)
            return;

        _htmlParts = new List<string>();
        _plainParts = new List<string>();
        _htmlClass = SectionClass(db, target);
    }

    private void EndHtmlLook(CommandContext context)
    {
        if (_htmlParts == null)
            return;

        if (_htmlParts.Count > 0)
            context.NotifySection(_htmlClass ?? "THING", string.Join("\n", _htmlParts), string.Join("\n", _plainParts ?? new List<string>()));
        _htmlParts = null;
        _plainParts = null;
        _htmlClass = null;
    }

    private static string SectionClass(ObjectDatabase db, MUSHObject obj)
    {
        foreach (var _ in db.ByZone(obj.Id))
            return "ZONE";

        return obj.Type switch
        {
            ObjectType.Room => "ROOM",
            ObjectType.Exit => "EXIT",
            ObjectType.Player => "PLAYER",
            ObjectType.Thing => "THING",
            _ => "THING"
        };
    }

    private void ShowVisible(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject place, string header, bool contents, string? formatName = null)
    {
        bool privileged = viewer.IsWizard;
        bool hidden = contents && place.HasFlag("DARK") && !privileged;
        var visible = new List<MUSHObject>();
        if (!hidden)
        {
            if (contents)
            {
                foreach (var item in db.GetContents(place.Id))
                {
                    if (item.Id == viewer.Id)
                        continue;
                    if (item.HasFlag("DARK") && !privileged)
                        continue;
                    visible.Add(item);
                }
            }
            else
            {
                bool roomDark = place.HasFlag("DARK");
                foreach (var exit in db.GetExits(place.Id))
                {
                    if (privileged || (roomDark ? exit.HasFlag("LIGHT") : !exit.HasFlag("DARK")))
                        visible.Add(exit);
                }
            }
        }

        if (formatName != null)
        {
            string? formatted = FormatIfSet(
                context,
                db,
                viewer,
                place,
                formatName,
                string.Join(' ', visible.Select(item => item.Id.ToString())),
                string.Join('|', visible.Select(item => StyledName(context, db, viewer, item))));
            if (formatted != null)
            {
                Tell(context, viewer.Id, formatted);
                return;
            }
        }

        if (visible.Count == 0)
            return;

        var lines = new List<string> { header };
        foreach (var item in visible)
            lines.Add("  " + StyledName(context, db, viewer, item));
        TellWrapped(context, viewer.Id, string.Join("\n", lines), contents ? "contents" : "exits");
    }

    private void TellName(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject obj)
    {
        string styled = StyledName(context, db, viewer, obj);
        string? format = FormatIfSet(context, db, viewer, obj, "NAMEFORMAT", obj.Id.ToString(), styled);
        if (format != null)
            Tell(context, viewer.Id, format);
        else
            TellWrapped(context, viewer.Id, styled, "name");
    }

    private void TellDescription(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject host, string bodyName, string formatName, string? fallback)
    {
        string? body = EvalAttr(context, host, viewer, bodyName);
        string? format = FormatIfSet(context, db, viewer, host, formatName, body ?? string.Empty);
        if (format != null)
            Tell(context, viewer.Id, format);
        else
            TellWrapped(context, viewer.Id, body ?? fallback, "description");
    }

    private string? FormatIfSet(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject host, string name, params string[] args)
    {
        var attr = host.GetAttribute(name, db);
        if (attr == null || string.IsNullOrWhiteSpace(attr.Value))
            return null;
        string? text = FormatAttributes.Evaluate(db, _evaluator, host, viewer.Id, context.Enactor, name, context, args);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private string? EvalAttr(CommandContext context, MUSHObject obj, MUSHObject viewer, string name)
    {
        var attr = obj.GetAttribute(name);
        if (attr == null || string.IsNullOrWhiteSpace(attr.Value))
            return null;

        if (_evaluator == null)
            return attr.Value;

        var evalCtx = new EvaluationContext(obj.Id, context.Enactor, caller: viewer.Id, location: obj.Location);
        evalCtx.UseCommand(context.PercentRaw, context.PercentEvaluated);
        evalCtx.CurrentAttribute = $"{obj.Id}/{name}";
        var text = _evaluator.Evaluate(attr.Value, evalCtx);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private void Tell(CommandContext context, Dbref viewer, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (_htmlParts != null && viewer == context.Executor)
        {
            _htmlParts.Add(message);
            _plainParts?.Add(message);
            return;
        }

        if (viewer == context.Executor)
            context.Notify(message);
        else
            context.NotifyTarget(viewer, message);
    }

    private void TellWrapped(CommandContext context, Dbref viewer, string? message, string htmlClass)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (_htmlParts != null && viewer == context.Executor)
        {
            _htmlParts.Add($"<div class='{htmlClass}'>{message}</div>");
            _plainParts?.Add(message);
            return;
        }

        foreach (string line in message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (line.Length > 0)
                Tell(context, viewer, line);
        }
    }

    private static void TellOthers(CommandContext context, Dbref place, Dbref viewer, string? message)
    {
        if (string.IsNullOrWhiteSpace(message) || !place.IsValid)
            return;

        context.NotifyExcept(place, viewer, message);
    }

    private static string VisibleName(MUSHObject obj)
    {
        int semi = obj.Name.IndexOf(';');
        return semi > 0 ? obj.Name[..semi] : obj.Name;
    }

    private string StyledName(CommandContext context, ObjectDatabase db, MUSHObject viewer, MUSHObject obj)
        => FormatAttributes.StyledName(db, _evaluator, obj, viewer.Id, context.Enactor, VisibleName(obj), context);
}
