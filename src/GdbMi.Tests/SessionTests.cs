namespace GdbMi.Tests;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GdbMi.Objects;
using GdbMi.Records;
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
        using var stdin = new StringWriter();
        using var session = new Session(new Mock<Process>().Object) { StandardInputWriter = stdin };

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
        using var session = new Session(new Mock<Process>().Object);

        var command = await session.SendCommandAsync("2-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(2, command.Token);

        command = await session.SendCommandAsync("-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(1, command.Token);

        command = await session.SendCommandAsync("-gdb-version", null, TestContext.CancellationToken);
        Assert.AreEqual(3, command.Token);
    }

    [TestMethod]
    public async Task SendCommandWithResultDelegate()
    {
        using var waitHandle = new AutoResetEvent(false);
        using var session = new Session(new Mock<Process>().Object);

        Action<Records.Record> @delegate = record =>
        {
            waitHandle.Set();

            Assert.IsNotNull(record);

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
        };

        var command = await session.SendCommandAsync("111-break-insert main", @delegate, TestContext.CancellationToken);
        Assert.AreEqual(111, command.Token);
        Assert.AreEqual("-break-insert main", command.Command);

        session.HandleStdout("111^done,bkpt={number=\"1\",type=\"breakpoint\",disp=\"keep\",enabled=\"y\",addr=\"0x08048564\",func=\"main\",file=\"myprog.c\",fullname=\"/home/myprog.c\",line=\"68\",thread-groups=[\"i1\"],times=\"0\"}");

        Assert.AreEqual(TaskStatus.RanToCompletion, command.CompletionSource.Task.Status);
        Assert.IsTrue(waitHandle.WaitOne(0));
    }

    [TestMethod]
    public async Task SendCommandCancelledThrows()
    {
        using var session = new Session(new Mock<Process>().Object);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);

        var command = await session.SendCommandAsync("111-gdb-version", null, cts.Token);
        await cts.CancelAsync();
        session.HandleStdout("111^done");

        Assert.AreEqual(TaskStatus.Canceled, command.CompletionSource.Task.Status);
        await Assert.ThrowsExactlyAsync<TaskCanceledException>(async () => await command);
    }

    [TestMethod]
    [DataRow("info registers", "-interpreter-exec console \"info registers\"")]
    [DataRow("print \"hi\"", "-interpreter-exec console \"print \\\"hi\\\"\"")]
    [DataRow("print \"C:\\\\\"", "-interpreter-exec console \"print \\\"C:\\\\\\\\\\\"\"")]
    public async Task SendCommandInterpreterExec(string cli, string expected)
    {
        using var stdin = new StringWriter();
        using var session = new Session(new Mock<Process>().Object) { StandardInputWriter = stdin };

        var command = await session.SendCommandAsync($"111{cli}", null, TestContext.CancellationToken);

        Assert.AreEqual(111, command.Token);
        Assert.AreEqual(expected, command.Command);
        Assert.AreEqual($"111{expected}{stdin.NewLine}", stdin.ToString());
    }

    [TestMethod]
    public async Task OutOfBandRecordsAreRaised()
    {
        var session = new Session(new Mock<Process>().Object);
        var asyncRecords = new List<AsyncRecord>();
        var streamRecords = new List<StreamRecord>();

        session.AsyncRecordReceived += (_, e) => asyncRecords.Add(e.Record);
        session.StreamRecordReceived += (_, e) => streamRecords.Add(e.Record);
        session.StreamRecordReceived += (_, _) => throw new InvalidOperationException("handler failure is contained");

        var command = await session.SendCommandAsync("13info registers", null, TestContext.CancellationToken);

        session.HandleStdout("~\"rax 0x0 0\\n\"");
        session.HandleStdout("13^done");
        session.HandleStdout("*stopped,reason=\"breakpoint-hit\"");
        session.HandleStdout("=thread-created,id=\"2\",group-id=\"i1\"");
        session.HandleStdout("(gdb)");

        var resultRecord = (ResultRecord)await command;
        Assert.AreEqual(13, resultRecord.Token);
        Assert.AreEqual("done", resultRecord.Class);

        Assert.HasCount(1, streamRecords);
        Assert.AreEqual("rax 0x0 0\n", streamRecords[0].Content);

        Assert.HasCount(2, asyncRecords);
        Assert.AreEqual("stopped", asyncRecords[0].Class);
        Assert.AreEqual("thread-created", asyncRecords[1].Class);
    }
}
