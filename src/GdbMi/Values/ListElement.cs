namespace GdbMi.Values;

using System;

/// <summary>
/// <c>ListElement</c> is an entry of a <seealso cref="ListValue"/>: either an unnamed <c>value</c>, or a named <c>result</c>.
/// </summary>
/// <remarks>
/// <see href="https://sourceware.org/gdb/onlinedocs/gdb/GDB_002fMI-Output-Syntax.html#GDB_002fMI-Output-Syntax"/>
/// </remarks>
public sealed class ListElement : IEquatable<ListElement>
{
    /// <summary>
    /// Constructs an unnamed <c>ListElement</c>.
    /// </summary>
    /// <param name="value">Element value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public ListElement(Value value)
        : this(null, value)
    {
    }

    /// <summary>
    /// Constructs a named <c>ListElement</c> from a <seealso cref="Result"/>.
    /// </summary>
    /// <param name="result">Element result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public ListElement(Result result)
        : this((result ?? throw new ArgumentNullException(nameof(result))).Variable, result.Value)
    {
    }

    /// <summary>
    /// Constructs <c>ListElement</c> with an optional name.
    /// </summary>
    /// <param name="variable">Name of the value, or null or empty for an unnamed value.</param>
    /// <param name="value">Element value.</param>
    /// <exception cref="ArgumentException"><paramref name="variable"/> is whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public ListElement(string variable, Value value)
    {
        if (!string.IsNullOrEmpty(variable))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(variable);
        }

        ArgumentNullException.ThrowIfNull(value);

        Variable = string.IsNullOrEmpty(variable) ? null : variable;

        Value = value;
    }

    /// <summary>
    /// Gets the variable of the element, or <c>null</c> if the element is unnamed.
    /// </summary>
    public string Variable { get; }

    /// <summary>
    /// Gets the value of the element.
    /// </summary>
    public Value Value { get; }

    /// <summary>
    /// Gets a value indicating whether the element is named, i.e. is a <c>result</c>.
    /// </summary>
    public bool IsResult
    {
        get => Variable is not null;
    }

    /// <summary>
    /// Converts the element to a <seealso cref="Result"/>.
    /// </summary>
    /// <returns>A <seealso cref="Result"/> with the same variable and value.</returns>
    /// <exception cref="InvalidOperationException">The element is unnamed.</exception>
    public Result ToResult()
    {
        if (!IsResult)
        {
            throw new InvalidOperationException("Unnamed element cannot be converted to a result.");
        }

        return new Result(Variable, Value);
    }

    /// <inheritdoc/>
    public override bool Equals(object obj)
    {
        return obj is ListElement other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(ListElement other)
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
        return IsResult ? $"{Variable}={Value}" : Value.ToString();
    }
}
