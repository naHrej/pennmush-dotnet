namespace PennMUSH.Core.MUSHcode;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using PennMUSH.Core.Database;
using PennMUSH.Core.Entities;
using PennMUSH.Core.Types;

public delegate string FunctionDispatcher(string functionName, EvaluationContext context, string[] args);

public class ExpressionEvaluator
{
    private const int MaxGlobalEvalDepth = 250;
    private static readonly AsyncLocal<int> _activeEvalDepth = new();

    private readonly FunctionDispatcher? _functionDispatcher;
    private readonly ObjectDatabase? _database;

    public Func<string, bool>? IsKnownFunction { get; set; }
    public Func<string, bool>? IsNoParseFunction { get; set; }

    public ExpressionEvaluator(FunctionDispatcher? functionDispatcher = null, ObjectDatabase? database = null)
    {
        _functionDispatcher = functionDispatcher;
        _database = database;
    }

    public string Evaluate(string expression, EvaluationContext context)
    {
        if (string.IsNullOrEmpty(expression))
            return string.Empty;

        int depth = _activeEvalDepth.Value;
        if (depth >= MaxGlobalEvalDepth)
            return MushError.FunctionRecursionLimitExceeded.Text();

        _activeEvalDepth.Value = depth + 1;
        try
        {
            return EvaluateCore(expression, context);
        }
        finally
        {
            _activeEvalDepth.Value = depth;
        }
    }

    private string EvaluateCore(string expression, EvaluationContext context)
    {
        if (!context.CheckExecutionBudget(out string? budgetError))
            return budgetError ?? MushError.ExecutionHalted.Text();

        var sb = new StringBuilder();
        int i = 0;
        // PennMUSH semantics (process_expression in src/parse.c): the candidate
        // function name at any '(' is ALL text output so far in this evaluation
        // (startpos to the current output position). A successful call truncates
        // the output buffer back to startpos and appends the result; startpos does
        // not move, so the candidate for a later '(' includes that result and any
        // text between. That is why "name(me) name(me)" does not chain the second
        // call (candidate becomes "Ada name") and why "hello(name(me))" stays
        // fully literal (candidate "hello" is unknown, so '(' is emitted and the
        // output now contains characters no function name may hold).

        while (i < expression.Length)
        {
            char c = expression[i];

            if (c == (char)92) // Backslash
            {
                if (i + 1 < expression.Length)
                {
                    sb.Append(expression[i + 1]);
                    i += 2;
                }
                else
                {
                    sb.Append((char)92);
                    i += 1;
                }
            }
            else if (c == (char)123) // '{'
            {
                int closeBrace = FindMatchingDelimiter(expression, i, (char)123, (char)125);
                if (closeBrace != -1)
                {
                    // Literal string within braces: strip outer braces and append verbatim
                    string literal = expression.Substring(i + 1, closeBrace - (i + 1));
                    sb.Append(literal);
                    i = closeBrace + 1;
                }
                else
                {
                    sb.Append((char)123);
                    i += 1;
                }
            }
            else if (c == (char)91) // '['
            {
                int closeBracket = FindMatchingDelimiter(expression, i, (char)91, (char)93);
                if (closeBracket != -1)
                {
                    string inner = expression.Substring(i + 1, closeBracket - (i + 1));
                    sb.Append(EvaluateBracketContent(inner, context));
                    i = closeBracket + 1;
                }
                else
                {
                    sb.Append((char)91);
                    i += 1;
                }
            }
            else if (c == (char)40 && IsKnownFunction != null) // '('
            {
                // Candidate name = everything output so far in this evaluation,
                // exactly as PennMUSH extracts the name from startpos to the
                // current output position. An unknown name emits '(' and scanning
                // continues; the output then holds characters no function name may
                // contain, so later candidates fail and the parenthesised content
                // stays literal.
                string candidate = sb.ToString();
                int close = FindMatchingDelimiter(expression, i, (char)40, (char)41);
                if (close != -1 && IsValidFunctionName(candidate) && IsKnownFunction!(candidate))
                {
                    string rawArgs = expression.Substring(i + 1, close - (i + 1));
                    // Truncate back to startpos (the beginning of this
                    // evaluation's output) and append the result, matching
                    // PennMUSH's "*bp = startpos" before the call.
                    sb.Clear();
                    sb.Append(CallFunction(candidate, rawArgs, context));
                    i = close + 1;
                }
                else
                {
                    sb.Append(c);
                    i += 1;
                }
            }
            else if (c == '$' && context.RegexCaptures != null)
            {
                if (i + 1 >= expression.Length)
                {
                    sb.Append('$');
                    i += 1;
                }
                else if (expression[i + 1] == '$')
                {
                    sb.Append('$');
                    i += 2;
                }
                else if (expression[i + 1] == '<')
                {
                    int endTag = expression.IndexOf('>', i + 2);
                    if (endTag != -1)
                    {
                        string capName = expression.Substring(i + 2, endTag - (i + 2));
                        sb.Append(context.GetRegexCapture(capName));
                        i = endTag + 1;
                    }
                    else
                    {
                        sb.Append('$');
                        i += 1;
                    }
                }
                else if (char.IsDigit(expression[i + 1]))
                {
                    sb.Append(context.GetRegexCapture(expression[i + 1].ToString()));
                    i += 2;
                }
                else
                {
                    sb.Append('$');
                    i += 1;
                }
            }
            else if (c == (char)37) // '%'
            {
                if (i + 1 >= expression.Length)
                {
                    sb.Append((char)37);
                    i += 1;
                }
                else
                {
                    char next = expression[i + 1];
                    if (next == (char)37) // %%
                    {
                        sb.Append((char)37);
                        i += 2;
                    }
                    else if (next == ' ')
                    {
                        sb.Append("% ");
                        i += 2;
                    }
                    else if (next == (char)114 || next == (char)82) // %r, %R
                    {
                        sb.Append((char)10);
                        i += 2;
                    }
                    else if (next == (char)116 || next == (char)84) // %t, %T
                    {
                        sb.Append((char)9);
                        i += 2;
                    }
                    else if (next == (char)98 || next == (char)66) // %b, %B
                    {
                        sb.Append((char)32);
                        i += 2;
                    }
                    else if (next == (char)35) // %#
                    {
                        sb.Append(context.Enactor.ToString());
                        i += 2;
                    }
                    else if (next == (char)33) // %!
                    {
                        sb.Append(context.Executor.ToString());
                        i += 2;
                    }
                    else if (next == (char)64) // %@
                    {
                        sb.Append(context.Caller.ToString());
                        i += 2;
                    }
                    else if (next == (char)108 || next == (char)76) // %l, %L
                    {
                        sb.Append(context.Location.ToString());
                        i += 2;
                    }
                    else if (char.IsDigit(next)) // %0-%9
                    {
                        sb.Append(context.GetArgument(next - (char)48));
                        i += 2;
                    }
                    else if (next is 'c' or 'C')
                    {
                        sb.Append(ApplyLeadingCase(context.CommandRaw, char.IsUpper(next)));
                        i += 2;
                    }
                    else if (next is 'u' or 'U')
                    {
                        sb.Append(ApplyLeadingCase(context.CommandEvaluated, char.IsUpper(next)));
                        i += 2;
                    }
                    else if (next == '=')
                    {
                        sb.Append(context.CurrentAttribute);
                        i += 2;
                    }
                    else if ((next == 'i' || next == 'I') && i + 2 < expression.Length)
                    {
                        char levelChar = expression[i + 2];
                        if (char.IsDigit(levelChar))
                        {
                            int level = levelChar - '0';
                            if (level < context.IterStack.Count)
                                sb.Append(context.IterStack[^(level + 1)].Text);
                            i += 3;
                        }
                        else if (levelChar == 'l' || levelChar == 'L')
                        {
                            if (context.IterStack.Count > 0)
                                sb.Append(context.IterStack[0].Text);
                            i += 3;
                        }
                        else
                        {
                            sb.Append(next);
                            i += 2;
                        }
                    }
                    else if ((next == '$') && i + 2 < expression.Length)
                    {
                        char levelChar = expression[i + 2];
                        sb.Append(SwitchText(context, levelChar));
                        i += 3;
                    }
                    else if (next == (char)113 || next == (char)81) // %q, %Q
                    {
                        if (i + 2 < expression.Length && expression[i + 2] == (char)60) // %q<name>
                        {
                            int endTag = expression.IndexOf((char)62, i + 3);
                            if (endTag != -1)
                            {
                                string regName = expression.Substring(i + 3, endTag - (i + 3));
                                sb.Append(context.GetRegister(regName));
                                i = endTag + 1;
                            }
                            else
                            {
                                sb.Append((char)37);
                                i += 1;
                            }
                        }
                        else if (i + 2 < expression.Length && char.IsLetterOrDigit(expression[i + 2])) // %q0, %qa
                        {
                            sb.Append(context.GetRegister(expression[i + 2].ToString()));
                            i += 3;
                        }
                        else
                        {
                            sb.Append((char)37);
                            i += 1;
                        }
                    }
                    else if (TrySubstitute(next, context, out string substituted))
                    {
                        sb.Append(substituted);
                        i += 2;
                    }
                    else if (next is 'v' or 'V' or 'w' or 'W' or 'x' or 'X')
                    {
                        if (i + 2 >= expression.Length)
                        {
                            sb.Append(c);
                            i += 1;
                        }
                        else
                        {
                            string attrName = string.Concat(
                                char.ToUpperInvariant(next),
                                char.ToUpperInvariant(expression[i + 2]));
                            string attrValue = ReadExecutorAttribute(context, attrName);
                            sb.Append(ApplyLeadingCase(attrValue, char.IsUpper(next)));
                            i += 3;
                        }
                    }
                    else
                    {
                        // Unknown substitution: preserve % and following character literally
                        sb.Append(c);
                        sb.Append(next);
                        i += 2;
                    }
                }
            }
            else
            {
                sb.Append(c);
                i += 1;
            }
        }

        return sb.ToString();
    }

    private string CallFunction(string funcName, string rawArgs, EvaluationContext context)
    {
        string[] parsedArgs = SplitArguments(rawArgs);
        // iter() replaces ## and #@ before the action runs. The action
        // must still contain those tokens when Iter receives it.
        bool rawArguments = (IsNoParseFunction != null && IsNoParseFunction(funcName))
            || funcName.Equals("iter", StringComparison.OrdinalIgnoreCase)
            || funcName.Equals("parse", StringComparison.OrdinalIgnoreCase);
        string[] evaluatedArgs = new string[parsedArgs.Length];
        for (int a = 0; a < parsedArgs.Length; a++)
            evaluatedArgs[a] = rawArguments ? parsedArgs[a] : Evaluate(parsedArgs[a], context);

        if (_functionDispatcher != null)
            return _functionDispatcher(funcName, context, evaluatedArgs);

        return MushError.FunctionNotFound.Text("function", funcName.ToUpperInvariant());
    }

    private string EvaluateBracketContent(string inner, EvaluationContext context)
    {
        if (string.IsNullOrWhiteSpace(inner))
            return string.Empty;

        int firstParen = inner.IndexOf((char)40);
        if (firstParen > 0 && inner.EndsWith((char)41))
        {
            string funcName = inner.Substring(0, firstParen).Trim();
            if (IsValidFunctionName(funcName))
            {
                string rawArgs = inner.Substring(firstParen + 1, inner.Length - firstParen - 2);
                return CallFunction(funcName, rawArgs, context);
            }
        }

        // Fallback: evaluate the inner content as an expression
        return Evaluate(inner, context);
    }

    private static bool IsValidFunctionName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (name == "@@") return true;
        foreach (char c in name)
        {
            if (!char.IsLetterOrDigit(c) && c != (char)95)
                return false;
        }
        return true;
    }

    private static string[] SplitArguments(string rawArgs)
    {
        if (string.IsNullOrEmpty(rawArgs))
            return Array.Empty<string>();

        var args = new List<string>();
        var current = new StringBuilder();
        int parenDepth = 0;
        int bracketDepth = 0;
        int braceDepth = 0;

        for (int i = 0; i < rawArgs.Length; i++)
        {
            char c = rawArgs[i];
            if (c == (char)92 && i + 1 < rawArgs.Length)
            {
                current.Append(c);
                current.Append(rawArgs[++i]);
                continue;
            }

            if (c == (char)123) braceDepth++;
            else if (c == (char)125 && braceDepth > 0) braceDepth--;
            else if (c == (char)91) bracketDepth++;
            else if (c == (char)93 && bracketDepth > 0) bracketDepth--;
            else if (c == (char)40) parenDepth++;
            else if (c == (char)41 && parenDepth > 0) parenDepth--;

            if (c == (char)44 && parenDepth == 0 && bracketDepth == 0 && braceDepth == 0)
            {
                args.Add(current.ToString().TrimStart());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        args.Add(current.ToString().TrimStart());
        return args.ToArray();
    }

    private static int FindMatchingDelimiter(string text, int startIndex, char openChar, char closeChar)
    {
        int depth = 0;
        int braceDepth = 0;

        for (int i = startIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (c == (char)92 && i + 1 < text.Length)
            {
                i++;
                continue;
            }

            if (openChar != (char)123)
            {
                if (c == (char)123)
                {
                    braceDepth++;
                    continue;
                }
                if (c == (char)125 && braceDepth > 0)
                {
                    braceDepth--;
                    continue;
                }
                if (braceDepth > 0)
                {
                    continue;
                }
            }

            if (c == openChar)
            {
                depth++;
            }
            else if (c == closeChar)
            {
                depth--;
                if (depth == 0)
                    return i;
            }
        }
        return -1;
    }

    private bool TrySubstitute(char code, EvaluationContext context, out string value)
    {
        bool capitalize = char.IsUpper(code);
        switch (char.ToLowerInvariant(code))
        {
            case 'n':
                value = ApplyLeadingCase(EnactorName(context), capitalize);
                return true;
            case 'k':
                value = ApplyLeadingCase(EnactorMoniker(context), capitalize);
                return true;
            case 's':
                value = ApplyLeadingCase(Pronoun(context, Subject), capitalize);
                return true;
            case 'o':
                value = ApplyLeadingCase(Pronoun(context, Objective), capitalize);
                return true;
            case 'p':
                value = ApplyLeadingCase(Pronoun(context, Possessive), capitalize);
                return true;
            case 'a':
                value = ApplyLeadingCase(Pronoun(context, AbsolutePossessive), capitalize);
                return true;
            case ':':
                value = EnactorObjectId(context);
                return true;
            case '+':
                value = context.Arguments.Length.ToString();
                return true;
            case '~':
                value = AccentedEnactorName(context);
                return true;
            case '?':
                value = $"{context.InvocationCount} {context.RecursionDepth}";
                return true;
            default:
                value = string.Empty;
                return false;
        }
    }

    private MUSHObject? FindObject(Dbref dbref)
    {
        if (_database == null || !dbref.IsValid)
            return null;
        return _database.GetObject(dbref);
    }

    private string EnactorName(EvaluationContext context)
    {
        return FindObject(context.Enactor)?.Name ?? MushError.Nothing.Text();
    }

    private string AccentedEnactorName(EvaluationContext context)
    {
        var obj = FindObject(context.Enactor);
        if (obj == null)
            return MushError.Nothing.Text();
        string accent = obj.GetAttribute("NAMEACCENT", _database)?.Value ?? string.Empty;
        if (accent.Length == 0 || accent.Length != obj.Name.Length)
            return obj.Name;
        return Functions.TextFormatFunctions.AccentFunc(context, [obj.Name, accent]);
    }

    private static string SwitchText(EvaluationContext context, char levelChar)
    {
        if (context.SwitchStack.Count == 0)
            return MushError.OutOfRange.Text();
        int level;
        if (levelChar is 'l' or 'L')
            level = context.SwitchStack.Count - 1;
        else if (char.IsDigit(levelChar))
            level = levelChar - '0';
        else
            return MushError.ArgumentMustBeInteger.Text();
        if (level < 0 || level >= context.SwitchStack.Count)
            return MushError.OutOfRange.Text();
        return context.SwitchStack[^(level + 1)];
    }

    private string EnactorMoniker(EvaluationContext context)
    {
        var obj = FindObject(context.Enactor);
        if (obj == null)
            return MushError.Nothing.Text();
        var attr = obj.GetAttribute("MONIKER", _database);
        return attr != null && !string.IsNullOrEmpty(attr.Value) ? attr.Value : obj.Name;
    }

    private string EnactorObjectId(EvaluationContext context)
    {
        var obj = FindObject(context.Enactor);
        return obj == null ? MushError.Nothing.Text() : $"{obj.Id}:{obj.CreationTime.ToUnixTimeSeconds()}";
    }

    private string Pronoun(EvaluationContext context, Func<string, string> select)
    {
        var obj = FindObject(context.Enactor);
        if (obj == null)
            return MushError.Nothing.Text();
        string sex = obj.GetAttribute("SEX", _database)?.Value ?? string.Empty;
        return select(sex);
    }

    private string ReadExecutorAttribute(EvaluationContext context, string name)
    {
        return FindObject(context.Executor)?.GetAttribute(name, _database)?.Value ?? string.Empty;
    }

    private static string Subject(string sex) => Gender(sex) switch
    {
        "male" => "he",
        "female" => "she",
        "plural" => "they",
        _ => "it"
    };

    private static string Objective(string sex) => Gender(sex) switch
    {
        "male" => "him",
        "female" => "her",
        "plural" => "them",
        _ => "it"
    };

    private static string Possessive(string sex) => Gender(sex) switch
    {
        "male" => "his",
        "female" => "her",
        "plural" => "their",
        _ => "its"
    };

    private static string AbsolutePossessive(string sex) => Gender(sex) switch
    {
        "male" => "his",
        "female" => "hers",
        "plural" => "theirs",
        _ => "its"
    };

    private static string Gender(string sex)
    {
        return sex.Trim().ToLowerInvariant() switch
        {
            "male" or "m" => "male",
            "female" or "f" => "female",
            "plural" or "p" => "plural",
            _ => "neuter"
        };
    }

    private static string ApplyLeadingCase(string value, bool capitalize)
    {
        if (!capitalize || string.IsNullOrEmpty(value))
            return value;

        int i = 0;
        while (i < value.Length && value[i] == '\x1B' && i + 1 < value.Length && value[i + 1] == '[')
        {
            int end = i + 2;
            while (end < value.Length && (char.IsDigit(value[end]) || value[end] == ';' || value[end] == '?'))
                end++;
            if (end < value.Length && char.IsLetter(value[end]))
            {
                i = end + 1;
                continue;
            }
            break;
        }

        if (i >= value.Length)
            return value;

        char upper = char.ToUpperInvariant(value[i]);
        if (upper == value[i])
            return value;

        return string.Concat(value.AsSpan(0, i), new ReadOnlySpan<char>(ref upper), value.AsSpan(i + 1));
    }

}
