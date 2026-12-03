namespace GdbMi;

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GdbMi.Records;

public class Session : RedirectProcess
{
    private readonly ConcurrentDictionary<int, CommandData<Record>> sessionCommands = new ();

    private int commandToken;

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

    /// <inheritdoc/>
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
            await SendCommandAsync(FormattableString.Invariant($"{commandData.Token}{commandData.Command}"), cts.Token).ConfigureAwait(false);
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

    static private CommandData<Record> CreateCommandData(int token, string command, TaskCompletionSource<Record> tcs, Action<Record> @delegate, CancellationToken cancellationToken) => new CommandData<Record>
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
            case AsyncRecord:
                break;
            case StreamRecord:
                break;
            case ResultRecord:
                break;
            default:
                throw new NotImplementedException();
        }

        if (record is ResultRecord { Token: int token } resultRecord && sessionCommands.TryRemove(token, out var commandData))
        {
            try
            {
                commandData.CancellationToken.ThrowIfCancellationRequested();

                commandData.ResultDelegate?.Invoke(resultRecord);

                commandData.CompletionSource?.SetResult(resultRecord);
            }
            catch (Exception e)
            {
                commandData.CompletionSource?.SetException(e);
            }
        }
    }
}
