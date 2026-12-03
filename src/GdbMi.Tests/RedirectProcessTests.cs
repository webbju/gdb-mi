namespace GdbMi.Tests;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class RedirectProcessTests
{
    [TestMethod]
    [Timeout(60000, CooperativeCancellation = true)]
    public async Task PipesAndExitAreDelivered()
    {
        // 'dotnet' is available wherever the tests run; an unknown command writes to stderr and exits non-zero.
        using var process = new RecordingProcess(RedirectProcess.CreateDefaultStartInfo("cmd", "/c \"echo stdout && echo stderr>&2 && exit 123\"", Directory.GetCurrentDirectory()));

        process.Start();

        Assert.AreEqual(123, await process.Exited.Task);
        Assert.IsTrue(SpinWait.SpinUntil(() => !process.Stdout.IsEmpty, 5000), "expected stdout");
        Assert.IsTrue(SpinWait.SpinUntil(() => !process.Stderr.IsEmpty, 5000), "expected stderr");
    }

    private sealed class RecordingProcess(ProcessStartInfo startInfo) : RedirectProcess(startInfo)
    {
        public ConcurrentQueue<string> Stdout { get; } = new();

        public ConcurrentQueue<string> Stderr { get; } = new ();

        public TaskCompletionSource<int> Exited { get; } = new (TaskCreationOptions.RunContinuationsAsynchronously);

        internal override void HandleStdout(string stdout) => Stdout.Enqueue(stdout);

        internal override void HandleStderr(string stderr) => Stderr.Enqueue(stderr);

        internal override void HandleExit(int exitCode) => Exited.TrySetResult(exitCode);
    }
}
