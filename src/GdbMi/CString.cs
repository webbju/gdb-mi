namespace GdbMi;

using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Encoding and decoding of GDB/MI <c>c-string</c> content.
/// </summary>
/// <remarks>
/// <para>GDB escapes c-strings with C-style sequences: <c>\\ \" \n \t \r \a \b \f \v \e</c> and octal <c>\NNN</c>.</para>
/// <para>Octal escapes encode individual bytes, which are decoded as UTF-8 so that escaped multi-byte characters round-trip.</para>
/// <para><see href="https://sourceware.org/gdb/current/onlinedocs/gdb.html/GDB_002fMI-Output-Syntax.html"/>.</para>
/// </remarks>
internal static class CString
{
    /// <summary>
    /// Decodes c-string content (without surrounding quotes) into its literal value.
    /// </summary>
    /// <param name="content">Escaped content between the quotes of a c-string.</param>
    /// <returns>Unescaped string.</returns>
    public static string Unescape(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.Contains('\\', StringComparison.Ordinal))
        {
            return content;
        }

        var bytes = new List<byte>(content.Length);

        Span<byte> utf8 = stackalloc byte[4];

        for (int i = 0; i < content.Length; ++i)
        {
            char c = content[i];

            if (c != '\\' || i + 1 >= content.Length)
            {
                AppendUtf8(bytes, content, ref i, utf8);
                continue;
            }

            char e = content[++i];

            switch (e)
            {
                case 'n': bytes.Add((byte)'\n'); break;
                case 't': bytes.Add((byte)'\t'); break;
                case 'r': bytes.Add((byte)'\r'); break;
                case 'a': bytes.Add(0x07); break;
                case 'b': bytes.Add(0x08); break;
                case 'f': bytes.Add(0x0C); break;
                case 'v': bytes.Add(0x0B); break;
                case 'e': bytes.Add(0x1B); break;
                case >= '0' and <= '7':
                {
                    int value = 0;
                    int digits = 0;

                    while (digits < 3 && i < content.Length && content[i] is >= '0' and <= '7')
                    {
                        value = (value * 8) + (content[i] - '0');
                        ++digits;
                        ++i;
                    }

                    --i;
                    bytes.Add((byte)value);
                    break;
                }

                default:
                    // \\, \" and any unrecognised escape decode to the escaped character itself.
                    AppendUtf8(bytes, content, ref i, utf8);
                    break;
            }
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    /// <summary>
    /// Encodes a literal value as c-string content (without surrounding quotes).
    /// </summary>
    /// <param name="value">Literal value.</param>
    /// <returns>Escaped content suitable for placing between the quotes of a c-string.</returns>
    public static string Escape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var builder = new StringBuilder(value.Length);

        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': builder.Append(@"\\"); break;
                case '"': builder.Append("\\\""); break;
                case '\n': builder.Append(@"\n"); break;
                case '\t': builder.Append(@"\t"); break;
                case '\r': builder.Append(@"\r"); break;
                case '\a': builder.Append(@"\a"); break;
                case '\b': builder.Append(@"\b"); break;
                case '\f': builder.Append(@"\f"); break;
                case '\v': builder.Append(@"\v"); break;
                case '\u001B': builder.Append(@"\e"); break;
                default: builder.Append(c); break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Decodes a quoted c-string (including surrounding quotes). Content which is not quoted is returned unchanged.
    /// </summary>
    /// <param name="text">Text which may be a quoted c-string.</param>
    /// <returns>Unescaped string.</returns>
    public static string UnquoteAndUnescape(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            return Unescape(text[1..^1]);
        }

        return text;
    }

    private static void AppendUtf8(List<byte> bytes, string content, ref int index, Span<byte> buffer)
    {
        // Keep surrogate pairs together so they encode as a single code point.
        int length = char.IsHighSurrogate(content[index]) && index + 1 < content.Length && char.IsLowSurrogate(content[index + 1]) ? 2 : 1;

        int count = Encoding.UTF8.GetBytes(content.AsSpan(index, length), buffer);

        for (int b = 0; b < count; ++b)
        {
            bytes.Add(buffer[b]);
        }

        index += length - 1;
    }
}
