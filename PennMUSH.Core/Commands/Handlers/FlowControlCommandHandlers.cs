namespace PennMUSH.Core.Commands.Handlers;

using System;
using System.Collections.Generic;
using PennMUSH.Core.Database;
using PennMUSH.Core.Entities;
using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Queue;
using PennMUSH.Core.Types;

public class SwitchCommandHandler : ICommandHandler
{
    private readonly ExpressionEvaluator? _evaluator;
    private readonly CommandDispatcher _dispatcher;

    public string Name => "@switch";

    public SwitchCommandHandler(CommandDispatcher dispatcher, ExpressionEvaluator? evaluator = null)
    {
        _dispatcher = dispatcher;
        _evaluator = evaluator;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        if (string.IsNullOrWhiteSpace(context.LeftArg) || string.IsNullOrWhiteSpace(context.RightArg))
        {
            string name = string.IsNullOrEmpty(context.CommandName) ? "@switch" : context.CommandName;
            context.Notify(Feedback.UsageExpressionPatternActionPatternActionDefault, ("value", $"{name}"));
            return false;
        }

        string expr = context.LeftArg;
        if (_evaluator != null)
        {
            var evalCtx = new EvaluationContext(context.Executor, context.Enactor, args: context.PositionalArgs);
            evalCtx.UseCommand(context.PercentRaw, context.PercentEvaluated);
            foreach (var register in context.Registers)
                evalCtx.SetRegister(register.Key, register.Value);
            expr = _evaluator.Evaluate(expr, evalCtx);
            foreach (var register in evalCtx.Registers)
                context.Registers[register.Key] = register.Value;
        }

        // Split right arg by commas (respecting braces if needed)
        var pairs = SplitArgs(context.RightArg);
        bool select = context.CommandName.Equals("@select", StringComparison.OrdinalIgnoreCase);
        bool firstOnly = select || context.Switches.Contains("first") || !context.Switches.Contains("all");
        bool matched = false;

        for (int i = 0; i < pairs.Count; i += 2)
        {
            if (i + 1 >= pairs.Count)
            {
                // Odd last argument is the default action
                if (!matched)
                {
                    ExecuteAction(context.Executor, pairs[i], db, context);
                }
                break;
            }

            string pattern = pairs[i].Trim();
            string action = pairs[i + 1].Trim();

            if (PatternMatcher.Match(pattern, expr, out _))
            {
                matched = true;
                ExecuteAction(context.Executor, action, db, context);
                if (firstOnly) break;
            }
        }

        return true;
    }

    private void ExecuteAction(Dbref executor, string action, ObjectDatabase db, CommandContext parentContext)
    {
        string body = StripOuterBraces(action.Trim());
        foreach (string piece in IncludeCommandHandler.SplitCommands(body))
        {
            var res = _dispatcher.DispatchQueued(executor, piece, db, parentContext.Enactor, parentContext.PositionalArgs, parentContext.Registers, parentContext.PercentRaw, parentContext.PercentEvaluated);
            foreach (var register in res.Registers)
                parentContext.Registers[register.Key] = register.Value;
            foreach (var note in res.TargetedNotifications) parentContext.TargetedNotifications.Add(note);
            foreach (var note in res.Notifications) parentContext.Notifications.Add(note);
        }
    }

    private static string StripOuterBraces(string text)
    {
        if (text.Length < 2 || text[0] != '{' || text[^1] != '}')
            return text;

        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length) { i++; continue; }
            if (c == '{') depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0 && i < text.Length - 1)
                    return text;
            }
        }
        return depth == 0 ? text[1..^1].Trim() : text;
    }

    private static List<string> SplitArgs(string input)
    {
        var list = new List<string>();
        int depth = 0;
        int start = 0;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c == '\\' && i + 1 < input.Length) { i++; continue; }
            if (c is '[' or '{' or '(') depth++;
            else if (c is ']' or '}' or ')') depth = Math.Max(0, depth - 1);
            else if (c == ',' && depth == 0)
            {
                list.Add(input.Substring(start, i - start));
                start = i + 1;
            }
        }

        if (start < input.Length)
        {
            list.Add(input.Substring(start));
        }

        return list;
    }
}

public class DolistCommandHandler : ICommandHandler
{
    private readonly ExpressionEvaluator? _evaluator;
    private readonly CommandDispatcher _dispatcher;

    public string Name => "@dolist";

    public DolistCommandHandler(CommandDispatcher dispatcher, ExpressionEvaluator? evaluator = null)
    {
        _dispatcher = dispatcher;
        _evaluator = evaluator;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        if (string.IsNullOrWhiteSpace(context.LeftArg) || string.IsNullOrWhiteSpace(context.RightArg))
        {
            context.Notify(Feedback.UsageDolistListCommand);
            return false;
        }

        string rawList = context.LeftArg;
        if (_evaluator != null)
        {
            var evalCtx = new EvaluationContext(context.Executor, context.Enactor, args: context.PositionalArgs);
            evalCtx.UseCommand(context.PercentRaw, context.PercentEvaluated);
            foreach (var register in context.Registers)
                evalCtx.SetRegister(register.Key, register.Value);
            rawList = _evaluator.Evaluate(rawList, evalCtx);
            foreach (var register in evalCtx.Registers)
                context.Registers[register.Key] = register.Value;
        }

        var items = rawList.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string template = IncludeCommandHandler.Unwrap(context.RightArg);

        for (int i = 0; i < items.Length; i++)
        {
            string item = items[i];
            string substituted = template
                .Replace("##", item)
                .Replace("#@", (i + 1).ToString());

            foreach (string piece in IncludeCommandHandler.SplitCommands(substituted))
            {
                var res = _dispatcher.DispatchQueued(context.Executor, piece, db, context.Enactor, context.PositionalArgs, context.Registers, context.PercentRaw, context.PercentEvaluated);
                foreach (var register in res.Registers)
                    context.Registers[register.Key] = register.Value;
                foreach (var note in res.TargetedNotifications) context.TargetedNotifications.Add(note);
                foreach (var note in res.Notifications) context.Notifications.Add(note);
            }
        }

        return true;
    }
}

public class TriggerCommandHandler : ICommandHandler
{
    private readonly ExpressionEvaluator? _evaluator;
    private readonly CommandDispatcher _dispatcher;

    public string Name => "@trigger";

    public TriggerCommandHandler(CommandDispatcher dispatcher, ExpressionEvaluator? evaluator = null)
    {
        _dispatcher = dispatcher;
        _evaluator = evaluator;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        if (string.IsNullOrWhiteSpace(context.LeftArg))
        {
            context.Notify(Feedback.UsageTriggerObjAttrArgs);
            return false;
        }

        string targetStr = context.LeftArg;
        int slash = targetStr.IndexOf('/');
        if (slash == -1)
        {
            context.Notify(Feedback.YouMustSpecifyBothAnObjectAndAttributeObjAttr);
            return false;
        }

        string objRef = targetStr.Substring(0, slash).Trim();
        string attrName = targetStr.Substring(slash + 1).Trim();

        var target = ResolveTarget(objRef, context.Executor, db);
        if (target == null)
        {
            context.Notify(Feedback.ICantFindThatObject);
            return false;
        }

        var attr = target.GetAttribute(attrName);
        if (attr == null || string.IsNullOrWhiteSpace(attr.Value))
        {
            return false;
        }

        string[] args = string.IsNullOrWhiteSpace(context.RightArg)
            ? Array.Empty<string>()
            : context.RightArg.Split(',');

        string code = attr.Value;
        if (_evaluator != null)
        {
            var evalCtx = new EvaluationContext(target.Id, context.Executor, location: target.Location, args: args);
            evalCtx.UseCommand(context.PercentRaw, context.PercentEvaluated);
            evalCtx.CurrentAttribute = $"{target.Id}/{attrName}";
            code = _evaluator.Evaluate(code, evalCtx);
        }

        if (!string.IsNullOrWhiteSpace(code))
        {
            var res = _dispatcher.Dispatch(target.Id, code, db);
            foreach (var note in res.TargetedNotifications) context.TargetedNotifications.Add(note);
            if (target.Id == context.Executor)
                foreach (var note in res.Notifications) context.Notifications.Add(note);
            else
                foreach (var note in res.Notifications) context.NotifyTarget(target.Id, note);
        }

        if (!context.Switches.Contains("quiet"))
            context.Notify($"{target.Name} - Triggered.");

        return true;
    }

    private static MUSHObject? ResolveTarget(string nameOrRef, Dbref executor, ObjectDatabase db)
    {
        if (nameOrRef.Equals("me", StringComparison.OrdinalIgnoreCase))
            return db.GetObject(executor);
        if (nameOrRef.Equals("here", StringComparison.OrdinalIgnoreCase))
        {
            var exec = db.GetObject(executor);
            return exec != null && exec.Location.IsValid ? db.GetObject(exec.Location) : null;
        }
        if (nameOrRef.StartsWith('#') && int.TryParse(nameOrRef.Substring(1), out int id))
            return db.GetObject(new Dbref(id));
        return db.FindObject(nameOrRef);
    }
}

public class ForceCommandHandler : ICommandHandler
{
    private readonly CommandDispatcher _dispatcher;

    public string Name => "@force";

    public ForceCommandHandler(CommandDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        if (string.IsNullOrWhiteSpace(context.LeftArg) || string.IsNullOrWhiteSpace(context.RightArg))
        {
            context.Notify(Feedback.UsageForceTargetCommand);
            return false;
        }

        var execObj = db.GetObject(context.Executor);
        var target = db.MatchObject(context.Executor, context.LeftArg.Trim());
        if (target == null)
        {
            context.Notify(Feedback.ICantFindThatTarget);
            return false;
        }

        if (execObj == null || (!execObj.IsWizard && target.Owner != context.Executor && target.Id != context.Executor))
        {
            context.Notify(Feedback.PermissionDenied);
            return false;
        }

        var res = _dispatcher.DispatchQueued(target.Id, context.RightArg.Trim(), db, context.Executor, context.PositionalArgs, context.Registers, context.PercentRaw, context.PercentEvaluated);
        foreach (var note in res.TargetedNotifications) context.TargetedNotifications.Add(note);
        foreach (var note in res.Notifications) context.Notifications.Add(note);
        return true;
    }
}

public class IfElseCommandHandler : ICommandHandler
{
    private readonly ExpressionEvaluator? _evaluator;
    private readonly CommandDispatcher _dispatcher;

    public string Name => "@ifelse";

    public IfElseCommandHandler(CommandDispatcher dispatcher, ExpressionEvaluator? evaluator = null)
    {
        _dispatcher = dispatcher;
        _evaluator = evaluator;
    }

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        if (string.IsNullOrWhiteSpace(context.LeftArg) || string.IsNullOrWhiteSpace(context.RightArg))
        {
            bool skip = context.CommandName.Equals("@skip", StringComparison.OrdinalIgnoreCase);
            string name = string.IsNullOrEmpty(context.CommandName) ? "@ifelse" : context.CommandName;
            string branches = skip ? "<false_action>[,<true_action>]" : "<true_action>[,<false_action>]";
            context.Notify(Feedback.UsageCondition, ("value", $"{name}"), ("value2", $"{branches}"));
            return false;
        }

        string cond = context.LeftArg;
        if (_evaluator != null)
        {
            var evalCtx = new EvaluationContext(context.Executor, context.Enactor);
            evalCtx.UseCommand(context.PercentRaw, context.PercentEvaluated);
            cond = _evaluator.Evaluate(cond, evalCtx);
        }

        bool isTrue = !string.IsNullOrWhiteSpace(cond) && cond.Trim() != "0" && !cond.Trim().StartsWith("#-");
        if (context.CommandName.Equals("@skip", StringComparison.OrdinalIgnoreCase))
            isTrue = !isTrue;
        var parts = context.RightArg.Split(new[] { ',' }, 2);

        string action = isTrue ? parts[0].Trim() : (parts.Length > 1 ? parts[1].Trim() : "");
        if (!string.IsNullOrEmpty(action))
        {
            var res = _dispatcher.Dispatch(context.Executor, action, db);
            foreach (var note in res.TargetedNotifications) context.TargetedNotifications.Add(note);
            foreach (var note in res.Notifications) context.Notifications.Add(note);
        }

        return true;
    }
}

public class CommentCommandHandler : ICommandHandler
{
    public string Name => "@@";

    public bool Execute(CommandContext context, ObjectDatabase db)
    {
        // Null command comment: does nothing
        return true;
    }
}
