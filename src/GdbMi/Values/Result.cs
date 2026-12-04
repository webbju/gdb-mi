namespace GdbMi.Values;

using System;

/// <summary>
/// <c>Result</c> represents a named <c>Value</c>, i.e. a <c>variable "=" value</c> pair.
/// </summary>
/// <remarks>
/// <para>A result is not itself a value: it only appears as an entry of a <seealso cref="TupleValue"/>, a <seealso cref="ListValue"/> of results, or a record.</para>
/// <see href="https://sourceware.org/gdb/onlinedocs/gdb/GDB_002fMI-Output-Syntax.html#GDB_002fMI-Output-Syntax"/>
/// </remarks>
public sealed class Result : IEquatable<Result>
{
    /// <summary>
    /// Construct <c>Result</c> with specified name and value.
    /// </summary>
    /// <param name="variable">Name of the value.</param>
    /// <param name="value">Named value.</param>
    /// <exception cref="ArgumentException"><paramref name="variable"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="variable"/> or <paramref name="value"/> is null.</exception>
    public Result(string variable, Value value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(variable);

        ArgumentNullException.ThrowIfNull(value);

        Variable = variable;

        Value = value;
    }

    /// <summary>
    /// Gets the variable of the result.
    /// </summary>
    public string Variable { get; }

    /// <summary>
    /// Gets the value of the result.
    /// </summary>
    public Value Value { get; }

    /// <summary>
    /// Deconstructs the result into its variable and value.
    /// </summary>
    /// <param name="variable">Name of the value.</param>
    /// <param name="value">Named value.</param>
    public void Deconstruct(out string variable, out Value value)
    {
        variable = Variable;

        value = Value;
    }

    /// <inheritdoc/>
    public override bool Equals(object obj)
    {
        return obj is Result other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(Result other)
    {
        return ReferenceEquals(this, other) || other is not null && string.Equals(Variable, other.Variable, StringComparison.Ordinal) && Equals(Value, other.Value);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Variable, Value);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Variable}={Value}";
    }
}
