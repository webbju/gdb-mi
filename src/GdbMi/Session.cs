namespace GdbMi;

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GdbMi.Records;
using Serilog;

public class Session : RedirectProcess
{
    private readonly ConcurrentDictionary<int, CommandData<Record>> sessionCommands = new ();

    private int commandToken;

    /// <summary>
    /// Constructs a <c>Session</c> which will launch GDB using the specified <see cref="ProcessStartInfo"/>.
    /// </summary>
    /// <param name="startInfo">Start information for the GDB process. Arguments should select the MI interpreter (e.g. <c>--interpreter=mi</c>), and standard input and output must be redirected; see <see cref="RedirectProcess.CreateDefaultStartInfo"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="startInfo"/> is null.</exception>
    /// <remarks>The process is not started until <see cref="RedirectProcess.Start"/> is called.</remarks>
    public Session(ProcessStartInfo startInfo)
        : base(startInfo)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    internal Session(Process process)
        : base(process)
    {
    }

    /// <summary>
    /// Raised for each async record (<c>*</c> exec, <c>+</c> status, <c>=</c> notify), e.g. <c>*stopped</c> or <c>=thread-created</c>.
    /// </summary>
    /// <remarks>
    /// Async records report target and debugger state changes and are generally not associated with a command.
    /// Handlers run synchronously on the stdout reader thread, in output order; exceptions they throw are logged.
    /// </remarks>
    public event EventHandler<RecordEventArgs<AsyncRecord>> AsyncRecordReceived;

    /// <summary>
    /// Raised for each stream record (<c>~</c> console, <c>@</c> target, <c>&amp;</c> log).
    /// </summary>
    /// <remarks>
    /// Console stream records carry the textual output of CLI commands, which precedes the command's result record.
    /// Handlers run synchronously on the stdout reader thread, in output order; exceptions they throw are logged.
    /// </remarks>
    public event EventHandler<RecordEventArgs<StreamRecord>> StreamRecordReceived;

    public async Task<CommandData<Record>> SendCommandAsync(string command, Action<Record> @delegate, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException($"'{nameof(command)}' cannot be null or whitespace.", nameof(command));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var userToken = Regex.Match(command, @"^\d+", RegexOptions.IgnoreCase);

        int token = default;

        if (userToken.Success && !int.TryParse(userToken.Value, NumberStyles.None, CultureInfo.InvariantCulture, out token))
        {
            throw new ArgumentException($"Token '{userToken.Value}' is out of range; tokens must fit in {typeof(int)}.", nameof(command));
        }

        command = userToken.Success ? command[(userToken.Index + userToken.Length) ..] : command;

        if (string.IsNullOrEmpty(command))
        {
            throw new ArgumentException($"{nameof(command)} is unexpectedly short", nameof(command));
        }
        else if (command[0] != '-')
        {
            command = $"-interpreter-exec console \"{CString.Escape(command)}\"";
        }

        CommandData<Record> commandData;

        var tcs = new TaskCompletionSource<Record>();

        if (userToken.Success)
        {
            commandData = CreateCommandData(token, command, tcs, @delegate, cancellationToken);

            if (!sessionCommands.TryAdd(commandData.Token, commandData))
            {
                throw new InvalidOperationException($"failed adding tracked command data, {token} already in use.");
            }
        }
        else
        {
            // Atomically allocate the next token, skipping any still held by a pending (e.g. user-tokened) command.
            // Masking keeps tokens non-negative on wrap-around, as GDB tokens are digit sequences.
            do
            {
                token = Interlocked.Increment(ref commandToken) & int.MaxValue;

                commandData = CreateCommandData(token, command, tcs, @delegate, cancellationToken);
            }
            while (!sessionCommands.TryAdd(token, commandData));
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            await WriteLineAsync(FormattableString.Invariant($"{commandData.Token}{commandData.Command}"), cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException e)
        {
            tcs.TrySetCanceled(e.CancellationToken);
        }
        catch (Exception e)
        {
            tcs.TrySetException(e);
            throw;
        }

        return commandData;
    }

    private static CommandData<Record> CreateCommandData(int token, string command, TaskCompletionSource<Record> tcs, Action<Record> @delegate, CancellationToken cancellationToken) => new()
    {
        Token = token,
        Command = command,
        CompletionSource = tcs,
        ResultDelegate = @delegate,
        CancellationToken = cancellationToken,
    };

    /// <inheritdoc/>
    internal override void HandleStdout(string stdout)
    {
        var record = Interpreter.ParseOutput(stdout);

        switch (record)
        {
            case null:
                return;
            case PromptRecord:
                break;
            case AsyncRecord asyncRecord:
                RaiseRecordEvent(AsyncRecordReceived, asyncRecord);
                return;
            case StreamRecord streamRecord:
                RaiseRecordEvent(StreamRecordReceived, streamRecord);
                return;
            case ResultRecord:
                break;
            default:
                throw new NotImplementedException();
        }

        if (record is ResultRecord { Token: int token } resultRecord && sessionCommands.TryRemove(token, out var commandData))
        {
            var tcs = commandData.CompletionSource;

            if (commandData.CancellationToken is CancellationToken ct && ct.IsCancellationRequested)
            {
                tcs.TrySetCanceled(ct);
                return;
            }

            try
            {
                commandData.ResultDelegate?.Invoke(resultRecord);
            }
            catch (Exception e)
            {
                Log.Warning(e, $"[{nameof(ResultRecord)}] deletegate threw exception.");
                tcs.TrySetException(e);
                return;
            }

            tcs.TrySetResult(resultRecord);
        }
    }

    private void RaiseRecordEvent<TRecord>(EventHandler<RecordEventArgs<TRecord>> handler, TRecord record)
        where TRecord : Record
    {
        try
        {
            handler?.Invoke(this, new RecordEventArgs<TRecord>(record));
        }
        catch (Exception e)
        {
            // Handlers run on the stdout reader thread; an escaping exception would terminate the process.
            Log.Warning(e, $"[{nameof(Session)}] {typeof(TRecord).Name} handler threw.");
        }
    }
}
