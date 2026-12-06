namespace GdbMi;

using System;
using GdbMi.Records;

/// <summary>
/// Event data for a GDB/MI record received from GDB.
/// </summary>
/// <typeparam name="TRecord">Type of record.</typeparam>
public class RecordEventArgs<TRecord> : EventArgs
    where TRecord : Record
{
    /// <summary>
    /// Constructs <c>RecordEventArgs</c> for the specified record.
    /// </summary>
    /// <param name="record">Received record.</param>
    public RecordEventArgs(TRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        Record = record;
    }

    /// <summary>
    /// Gets the received record.
    /// </summary>
    public TRecord Record { get; }
}
