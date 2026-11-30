namespace PennMUSH.Core.Commands;

using System;
using System.Collections.Generic;
using PennMUSH.Core.Types;

public class CommandContext
{
    public Dbref Executor { get; init; }
    public Dbref Enactor { get; init; }
    public string RawCommand { get; init; } = string.Empty;
    public string PercentRaw { get; set; } = string.Empty;
    public string PercentEvaluated { get; set; } = string.Empty;
    public string CommandName { get; init; } = string.Empty;
    public HashSet<string> Switches { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string Arguments { get; set; } = string.Empty;
    public string LeftArg { get; set; } = string.Empty;
    public string RightArg { get; set; } = string.Empty;
    public bool HasEquals { get; set; }
    public bool ArgumentsEvaluated { get; set; }
    public ActionFrame? Frame { get; set; }
    public string[]? PositionalArgs { get; set; }
    public Dictionary<string, string> Registers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<Notification> TargetedNotifications { get; } = new();
    public List<string> Notifications { get; } = new();

    public void Notify(string message)
    {
        Notify(message, default, false);
    }

    /// <summary>
    /// One record for the whole message. HTML clients wrap it once, so tags can
    /// span the lines inside it. Newlines stay newlines.
    /// </summary>
    public void NotifyBlock(string message)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Self, message, Executor, Block: true));
        Notifications.Add(message);
    }

    /// <summary>
    /// One look for an HTML client. The server wraps this text in a section.
    /// A telnet connection for the same player receives <paramref name="plain"/>, or the message itself.
    /// </summary>
    public void NotifySection(string sectionClass, string message, string? plain = null)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Self, message, Executor, SectionClass: sectionClass, SectionPlain: plain));
        Notifications.Add(message);
    }

    public void Notify(Feedback message, params (string Name, string Value)[] tokens)
    {
        Notify(message.Text(tokens));
    }

    public void Notify(string message, bool escapeHtml)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Self, message, Executor, EscapeHtml: escapeHtml));
        Notifications.Add(message);
    }

    public void Notify(string message, Dbref speaker, bool spoofable)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Self, message, Executor, Speaker: speaker, Spoofable: spoofable));
        Notifications.Add(message);
    }

    public void NotifyTarget(Dbref target, string message, bool prompt = false, Dbref speaker = default, bool spoofable = false)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Target, message, target, Prompt: prompt, Speaker: speaker, Spoofable: spoofable));
        if (target == Executor)
        {
            Notifications.Add(message);
        }
    }

    public void NotifyRoom(Dbref room, string message, Dbref speaker = default, bool spoofable = false)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Room, message, room, Speaker: speaker, Spoofable: spoofable));
        Notifications.Add(message);
    }

    public void NotifyExcept(Dbref room, Dbref except, string message, Dbref speaker = default, bool spoofable = false)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.RoomExcept, message, room, except, Speaker: speaker, Spoofable: spoofable));
        if (except != Executor)
        {
            Notifications.Add(message);
        }
    }

    public void NotifyBroadcast(string message, bool wizardOnly = false)
    {
        TargetedNotifications.Add(new Notification(wizardOnly ? NotificationScope.Wizards : NotificationScope.Broadcast, message));
        Notifications.Add(message);
    }

    public void NotifyProtocol(Dbref target, string fallbackMessage, string protocolType, object protocolPayload)
    {
        TargetedNotifications.Add(new Notification(NotificationScope.Target, fallbackMessage, target, default, protocolType, protocolPayload));
        if (target == Executor)
        {
            Notifications.Add(fallbackMessage);
        }
    }
}
