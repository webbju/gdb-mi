namespace GdbMi.Tests;

using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class CStringTests
{
    [TestMethod]
    [DataRow("plain", "plain")]
    [DataRow("", "")]
    [DataRow(@"a\""b", "a\"b")]
    [DataRow(@"C:\\", @"C:\")]
    [DataRow(@"line\n", "line\n")]
    [DataRow(@"\t\r\a\b\f\v\e", "\t\r\a\b\f\v\u001B")]
    [DataRow(@"\101\102", "AB")]
    [DataRow(@"\303\251", "\u00E9")] // UTF-8 bytes for e-acute as octal escapes
    [DataRow(@"\0", "\0")]
    [DataRow("\u00E9", "\u00E9")]
    [DataRow("\U0001F600", "\U0001F600")] // surrogate pair passes through
    [DataRow(@"\q", "q")]
    public void Unescape(string content, string expected)
    {
        Assert.AreEqual(expected, CString.Unescape(content));
    }

    [TestMethod]
    [DataRow("a\"b\\c\n\t", "a\\\"b\\\\c\\n\\t")]
    [DataRow("plain", "plain")]
    public void Escape(string value, string expected)
    {
        Assert.AreEqual(expected, CString.Escape(value));
        Assert.AreEqual(value, CString.Unescape(CString.Escape(value)));
    }

    [TestMethod]
    [DataRow("\"a\\\"b\"", "a\"b")]
    [DataRow("\"\"", "")]
    [DataRow("raw text", "raw text")]
    [DataRow("\"", "\"")]
    public void UnquoteAndUnescape(string text, string expected)
    {
        Assert.AreEqual(expected, CString.UnquoteAndUnescape(text));
    }
}
