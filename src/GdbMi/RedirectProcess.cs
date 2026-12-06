namespace GdbMi;

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

public abstract class RedirectProcess : IDisposable
{
    private int startTimestamp;

    private int lastOutputTimestamp;

    private TextWriter standardInputWriter = TextWriter.Null;

    /// <summary>
    /// Constructor which initializes a new instance of <see cref="RedirectProcess"/> with the specified <see cref="ProcessStartInfo"/>.
    /// </summary>
    protected RedirectProcess(ProcessStartInfo startInfo)
        : this(new Process()
        {
            StartInfo = startInfo ?? throw new ArgumentNullException(nameof(startInfo)),
            EnableRaisingEvents = true,
        })
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    internal RedirectProcess(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);

        Process = process;
    }

    /// <summary>
    /// Gets the underlying <see cref="Process"/> object.
    /// </summary>
    public Process Process { get; init; }

    /// <summary>
    /// Gets or sets the writer used to send input to the process. Replaced with the redirected standard input on <see cref="Start"/>.
    /// </summary>
    /// <remarks>Settable to allow unit tests to observe what is written to the process.</remarks>
    internal TextWriter StandardInputWriter
    {
        get => standardInputWriter;
        set => standardInputWriter = TextWriter.Synchronized(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);

        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Process.Dispose();

            standardInputWriter.Dispose();
        }
    }

    public static ProcessStartInfo CreateDefaultStartInfo(string filename, string arguments, string workingDirectory = null)
    {
        ArgumentNullException.ThrowIfNullOrWhiteSpace(filename);

        var startInfo = new ProcessStartInfo
        {
            FileName = filename,

            Arguments = arguments,

            WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(filename),

            CreateNoWindow = true,

            UseShellExecute = false,

            ErrorDialog = false,

            RedirectStandardOutput = true,

            RedirectStandardError = true,

            RedirectStandardInput = true,
        };

        return startInfo;
    }

    /// <summary>
    /// Starts the underlying process (see <see cref="System.Diagnostics.Process.Start()"/>) and begins asynchronously reading its redirected output.
    /// </summary>
    /// <remarks>
    /// Standard input, output, and error must be redirected (see <see cref="CreateDefaultStartInfo"/>). Once started, commands are written to the process's standard input.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The process could not be started, or its standard streams are not redirected.</exception>
    /// <seealso cref="System.Diagnostics.Process.Start()"/>
    public void Start()
    {
        if (Process.StartInfo.RedirectStandardOutput)
        {
            Process.OutputDataReceived += ProcessStdout;
        }

        if (Process.StartInfo.RedirectStandardError)
        {
            Process.ErrorDataReceived += ProcessStderr;
        }

        if (Process.EnableRaisingEvents)
        {
            Process.Exited += ProcessExited;
        }

        Log.Debug($"[{nameof(RedirectProcess)}] Start: {Process.StartInfo.FileName} (Args=\"{Process.StartInfo.Arguments}\" Pwd=\"{Process.StartInfo.WorkingDirectory}\")");

        startTimestamp = Environment.TickCount;

        lastOutputTimestamp = startTimestamp;

        if (!Process.Start())
        {
            throw new InvalidOperationException($"Could not start process: {Process.StartInfo.FileName}");
        }

        Process.BeginOutputReadLine();

        Process.BeginErrorReadLine();

        StandardInputWriter = Process.StandardInput;
    }

    /// <summary>
    /// Writes <paramref name="command"/>, followed by a line terminator, to the standard input of the process.
    /// </summary>
    /// <param name="command">Line to write, without a line terminator.</param>
    /// <param name="cancellationToken">Token to cancel the write.</param>
    /// <returns>A task which completes once the line has been written; it does not wait for any response.</returns>
    /// <remarks>Lines written before <see cref="Start"/> is called are discarded.</remarks>
    /// <exception cref="ArgumentException"><paramref name="command"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <seealso cref="System.IO.TextWriter.WriteLineAsync(ReadOnlyMemory{char}, CancellationToken)"/>
    public async Task WriteLineAsync(string command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNullOrWhiteSpace(command);

        Log.Debug($"[{nameof(RedirectProcess)}] SendCommand: {command}");

        await standardInputWriter.WriteLineAsync(command.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    private void ProcessStdout(object sender, DataReceivedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);

        lastOutputTimestamp = Environment.TickCount;

        Log.Debug($"[{nameof(RedirectProcess)}] ProcessStdout: {args.Data}");

        if (args.Data is null)
        {
            HandleStdoutClosed();
            return;
        }

        HandleStdout(args.Data);
    }

    internal virtual void HandleStdout(string stdout)
    {
        // Default implementation does nothing
    }

    internal virtual void HandleStdoutClosed()
    {
        // Default implementation does nothing
    }

    private void ProcessStderr(object sender, DataReceivedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);

        lastOutputTimestamp = Environment.TickCount;

        Log.Debug($"[{nameof(RedirectProcess)}] ProcessStderr: {args.Data}");

        if (args.Data is null)
        {
            HandleStderrClosed();
            return;
        }

        HandleStderr(args.Data);
    }

    internal virtual void HandleStderr(string stderr)
    {
        // Default implementation does nothing
    }

    internal virtual void HandleStderrClosed()
    {
        // Default implementation does nothing
    }

    private void ProcessExited(object sender, EventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (sender is Process p)
        {
            Log.Debug($"[{nameof(RedirectProcess)}] {p.StartInfo.FileName} exited ({p.ExitCode}) in {Environment.TickCount - startTimestamp} ms");

            HandleExit(p.ExitCode);
        }
    }

    internal virtual void HandleExit(int exitCode)
    {
        // Default implementation does nothing
    }
}
