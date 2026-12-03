namespace GdbMi.Tests;

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GdbMi.Objects;
using GdbMi.Values;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

[TestClass]
public class SessionTests
{
    public TestContext TestContext { get; set; }

    [TestMethod]
    public async Task SendCommandStdin()
    {
        var stdin = new StringWriter();
        var session = new Session(new Mock<Process>().Object) { StandardInputWriter = stdin };

        var command = await session.SendCommandAsync("111-break-insert main", null, TestContext.CancellationToken);
        Assert.AreEqual(111, command.Token);
        Assert.AreEqual("-break-insert main", command.Command);

        string[] lines = stdin.ToString().Split(stdin.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(1, lines);
        Assert.AreEqual("111-break-insert main", lines[0]);
    }

    [TestMethod]
    public async Task SendCommandUniqueTokens()
    {
        var session = new Session(new Mock<Process>().Object);

        var command = await session.SendCommandAsync("2-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(2, command.Token);

        command = await session.SendCommandAsync("-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(1, command.Token);

        command = await session.SendCommandAsync("-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(3, command.Token);
    }

    [TestMethod]
    [DataRow("info registers", "-interpreter-exec console \"info registers\"")]
    [DataRow("print \"hi\"", "-interpreter-exec console \"print \\\"hi\\\"\"")]
    [DataRow("print \"C:\\\\\"", "-interpreter-exec console \"print \\\"C:\\\\\\\\\\\"\"")]
    public async Task SendCommandInterpreterExec(string cli, string expected)
    {
        var stdin = new StringWriter();
        var session = new Session(new Mock<Process>().Object) { StandardInputWriter = stdin };

        var command = await session.SendCommandAsync($"111{cli}", null, TestContext.CancellationToken);

        Assert.AreEqual(111, command.Token);
        Assert.AreEqual(expected, command.Command);
        Assert.AreEqual($"111{expected}{stdin.NewLine}", stdin.ToString());
    }

    [TestMethod]
    public async Task MockSessionResponse()
    {
        var waitHandle = new AutoResetEvent(false);
        var session = new Session(new Mock<Process>().Object);

        var command = await session.SendCommandAsync("111-break-insert main", r => waitHandle.Set(), TestContext.CancellationToken);
        Assert.AreEqual(111, command.Token);
        Assert.AreEqual("-break-insert main", command.Command);

        session.HandleStdout("111^done,bkpt={number=\"1\",type=\"breakpoint\",disp=\"keep\",enabled=\"y\",addr=\"0x08048564\",func=\"main\",file=\"myprog.c\",fullname=\"/home/myprog.c\",line=\"68\",thread-groups=[\"i1\"],times=\"0\"}");

        var offloadTask = Task.Run(async () =>
        {
            var record = await command;
            Assert.IsNotNull(record);
            Assert.IsTrue(waitHandle.WaitOne(0));

            var breakpoint = new Breakpoint(record["bkpt"]);
            Assert.AreEqual(new ConstValue("1"), breakpoint["number"]);
            Assert.AreEqual(new ConstValue("breakpoint"), breakpoint["type"]);
            Assert.AreEqual(new ConstValue("keep"), breakpoint["disp"]);
            Assert.AreEqual(new ConstValue("y"), breakpoint["enabled"]);
            Assert.AreEqual(new ConstValue("0x08048564"), breakpoint["addr"]);
            Assert.AreEqual(new ConstValue("main"), breakpoint["func"]);
            Assert.AreEqual(new ConstValue("myprog.c"), breakpoint["file"]);
            Assert.AreEqual(new ConstValue("/home/myprog.c"), breakpoint["fullname"]);
            Assert.AreEqual(new ConstValue("68"), breakpoint["line"]);
            Assert.AreEqual(new ConstValue("0"), breakpoint["times"]);
            return record;
        });

        var offloadResult = await offloadTask;
        Assert.IsNotNull(offloadResult);
    }
}
