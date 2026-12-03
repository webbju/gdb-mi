namespace GdbMi;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GdbMi.Records;
using GdbMi.Values;

/// <summary>
/// <c>Interpreter</c> for the GDB Machine Interface (GDB/MI).
/// </summary>
/// <remarks>
/// <para>GDB/MI is a line based machine oriented text interface to GDB and is activated by specifying using the <c>--interpreter</c> command line option (<see href="https://sourceware.org/gdb/onlinedocs/gdb/Mode-Options.html#Mode-Options"/>).</para>
/// <para>It is specifically intended to support the development of systems which use the debugger as just one small component of a larger system.</para>
/// <para>GDB/MI documentation: <see href="https://sourceware.org/gdb/onlinedocs/gdb/GDB_002fMI.html#GDB_002fMI"/></para>
/// </remarks>
public static class Interpreter
{
    /// <summary>
    /// Parses and interprets GDB/MI output into a <seealso cref="Record"/>.
    /// </summary>
    /// <param name="line">Single line of GDB/MI output.</param>
    /// <returns>If successful, a <seealso cref="Record"/> result intepreted from <paramref name="line"/> contents, otherwise null.</returns>
    public static Record ParseOutput(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        switch (line)
        {
            case var _ when line.StartsWith(PromptRecord.Prompt, StringComparison.Ordinal):
                // GDB prompt. Waiting for input.
                return new PromptRecord();

            case var _ when line[0] == StreamRecord.ConsolePrefix:
                // Console stream record.
                return new StreamRecord(StreamRecord.StreamType.Console, CString.UnquoteAndUnescape(line[1..]));

            case var _ when line[0] == StreamRecord.TargetPrefix:
                // Target stream record.
                return new StreamRecord(StreamRecord.StreamType.Target, CString.UnquoteAndUnescape(line[1..]));

            case var _ when line[0] == StreamRecord.LogPrefix:
                // Log stream record.
                return new StreamRecord(StreamRecord.StreamType.Log, CString.UnquoteAndUnescape(line[1..]));
        }

        int bufferStartPos = 0;

        int bufferCurrentPos = bufferStartPos;

        int tokenEndPos = bufferStartPos;

        while (bufferCurrentPos < line.Length && char.IsAsciiDigit(line[bufferCurrentPos]))
        {
            tokenEndPos = bufferCurrentPos;

            ++bufferCurrentPos;
        }

        if (bufferCurrentPos >= line.Length)
        {
            return null; // only digits
        }

        char type = line[bufferCurrentPos];

        if (type is not (ResultRecord.ResultPrefix or AsyncRecord.ExecPrefix or AsyncRecord.StatusPrefix or AsyncRecord.NotifyPrefix))
        {
            return null; // missing prefix
        }

        int classEndPos = line.IndexOf(',', ++bufferCurrentPos);

        if (classEndPos < 0)
        {
            classEndPos = line.Length;
        }

        string @class = line[bufferCurrentPos..classEndPos];

        if (!IsValidClass(@class))
        {
            return null; // not GDB/MI output
        }

        // A token is "any sequence of digits". Tokens too large for int cannot belong to a Session command, so are treated as absent.
        int? token = int.TryParse(line.AsSpan(0, tokenEndPos + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int parsedToken) ? parsedToken : null;

        bufferCurrentPos = classEndPos + 1;

        string data = bufferCurrentPos < line.Length ? line[bufferCurrentPos..] : string.Empty;

        var results = SelectRecordResults(ParseBuffer(data));

        return type switch
        {
            ResultRecord.ResultPrefix => new ResultRecord(token, @class, results),
            AsyncRecord.ExecPrefix => new AsyncRecord(AsyncRecord.AsyncType.Exec, token, @class, results),
            AsyncRecord.StatusPrefix => new AsyncRecord(AsyncRecord.AsyncType.Status, token, @class, results),
            AsyncRecord.NotifyPrefix => new AsyncRecord(AsyncRecord.AsyncType.Notify, token, @class, results),
            var t => throw new NotImplementedException($"unhandled prefix: {t}"),
        };
    }

    /// <summary>
    /// Result and async classes are non-empty identifiers such as <c>done</c> or <c>thread-group-added</c>.
    /// </summary>
    static private bool IsValidClass(string @class)
    {
        return @class.Length > 0 && @class.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_');
    }

    static private List<Value> SelectRecordResults(IList<Value> list)
    {
        var results = new List<Value>(list.Count);

        foreach (Value value in list)
        {
            switch (value)
            {
                case ResultValue result:
                    results.Add(result);
                    break;

                case TupleValue tuple:
                    results.AddRange(tuple);
                    break;
            }
        }

        return results;
    }

    static private IList<Value> ParseBuffer(string buffer)
    {
        var results = new List<Value>();

        int bufferStartPos = 0;

        int bufferCurrentPos = bufferStartPos;

        int enclosureCount = 0;

        int enclosuresProcessed = 0;

        bool insideQuotationEnclosure = false;

        bool escapeSequence = false;

        string enclosureVariable = string.Empty;

        while (bufferCurrentPos < buffer.Length)
        {
            if ((buffer[bufferCurrentPos] == '=') && (enclosureCount == 0))
            {
                enclosureVariable = buffer[bufferStartPos..bufferCurrentPos];

                bufferStartPos = ++bufferCurrentPos;

                if (bufferCurrentPos >= buffer.Length)
                {
                    break; // malformed: variable without a value
                }
            }

            if (insideQuotationEnclosure)
            {
                // Structural characters are only meaningful outside c-strings.
                // Track escapes so that \" does not close the string but \\" does.
                if (escapeSequence)
                {
                    escapeSequence = false;
                }
                else if (buffer[bufferCurrentPos] == '\\')
                {
                    escapeSequence = true;
                }
                else if (buffer[bufferCurrentPos] == '\"')
                {
                    --enclosureCount;

                    insideQuotationEnclosure = false;
                }
            }
            else if ((buffer[bufferCurrentPos] == '[') || (buffer[bufferCurrentPos] == '{') || (buffer[bufferCurrentPos] == '\"'))
            {
                ++enclosureCount;

                insideQuotationEnclosure = buffer[bufferCurrentPos] == '\"';
            }
            else if ((buffer[bufferCurrentPos] == ']') || (buffer[bufferCurrentPos] == '}'))
            {
                --enclosureCount;
            }

            // Handle a nested enclosure, const-variable, or the end of a string.
            if (((bufferCurrentPos + 1) >= buffer.Length) || ((buffer[bufferCurrentPos + 1] == ',') && (enclosureCount == 0)))
            {
                string enclosedSegment = buffer[bufferStartPos..(bufferCurrentPos + 1)];

                if (enclosedSegment.StartsWith('[') && enclosedSegment.EndsWith(']'))
                {
                    string listValueStr = enclosedSegment[1..^1]; // remove exactly one [] container

                    var nestedResults = ParseBuffer(listValueStr);

                    var listValue = new ListValue(nestedResults);

                    if (string.IsNullOrEmpty(enclosureVariable))
                    {
                        results.Add(listValue);
                    }
                    else
                    {
                        results.Add(new ResultValue(enclosureVariable, listValue));
                    }
                }
                else if (enclosedSegment.StartsWith('{') && enclosedSegment.EndsWith('}'))
                {
                    string tupleValueStr = enclosedSegment[1..^1]; // remove exactly one {} container

                    var nestedResults = ParseBuffer(tupleValueStr);

                    var tupleValue = new TupleValue(nestedResults);

                    if (string.IsNullOrEmpty(enclosureVariable))
                    {
                        results.Add(tupleValue);
                    }
                    else
                    {
                        results.Add(new ResultValue(enclosureVariable, tupleValue));
                    }
                }
                else
                {
                    string constValueStr = CString.UnquoteAndUnescape(enclosedSegment);

                    var constValue = new ConstValue(constValueStr);

                    if (string.IsNullOrEmpty(enclosureVariable))
                    {
                        results.Add(constValue);
                    }
                    else
                    {
                        results.Add(new ResultValue(enclosureVariable, constValue));
                    }
                }

                ++enclosuresProcessed;

                enclosureVariable = string.Empty;

                insideQuotationEnclosure = false;

                escapeSequence = false;

                ++bufferCurrentPos;

                bufferStartPos = bufferCurrentPos + 1;
            }

            ++bufferCurrentPos;
        }

        return results;
    }
}
