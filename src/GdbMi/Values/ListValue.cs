namespace GdbMi.Values;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

/// <summary>
/// <c>ListValue</c> is an indexed collection of <c>ListElement</c> objects: unnamed values, named results, or both.
/// </summary>
/// <remarks>
/// <para>Indexing and enumeration always yield <seealso cref="Value"/> objects. For a list of results (e.g. <c>[frame={...},frame={...}]</c>), <see cref="Children"/> also provides the variable names.</para>
/// <see href="https://sourceware.org/gdb/onlinedocs/gdb/GDB_002fMI-Output-Syntax.html#GDB_002fMI-Output-Syntax"/>
/// </remarks>
public class ListValue : Value, IEquatable<ListValue>, IReadOnlyList<Value>
{
    /// <remarks>Despite naming. ReadOnlyCollection implements IReadOnlyList.</remarks>
    private readonly ReadOnlyCollection<ListElement> children;

    /// <summary>
    /// Constructs <c>ListValue</c> with specified elements.
    /// </summary>
    /// <param name="elements">Elements used to initialise underlying collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="elements"/> or one of its entries is null.</exception>
    public ListValue(IEnumerable<ListElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);

        ListElement[] array = elements.ToArray();

        if (Array.Exists(array, e => e is null))
        {
            throw new ArgumentNullException(nameof(elements), $"'{nameof(elements)}' contains null entries.");
        }

        this.children = new ReadOnlyCollection<ListElement>(array);
    }

    /// <summary>
    /// Constructs <c>ListValue</c> with specified (unnamed) values.
    /// </summary>
    /// <param name="values">Values used to initialise underlying collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> or one of its entries is null.</exception>
    public ListValue(IEnumerable<Value> values)
        : this(values?.Select(v => new ListElement(v)) ?? throw new ArgumentNullException(nameof(values)))
    {
    }

    /// <summary>
    /// Constructs <c>ListValue</c> with specified (named) results.
    /// </summary>
    /// <param name="results">Results used to initialise underlying collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> or one of its entries is null.</exception>
    public ListValue(IEnumerable<Result> results)
        : this(results?.Select(r => new ListElement(r)) ?? throw new ArgumentNullException(nameof(results)))
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    protected ListValue()
    {
        children = new ReadOnlyCollection<ListElement>(Array.Empty<ListElement>());
    }

    /// <summary>
    /// Gets the elements of this list, in output order.
    /// </summary>
    public IReadOnlyList<ListElement> Children
    {
        get => children;
    }

    /// <inheritdoc/>
    public override int Count
    {
        get => children.Count;
    }

    /// <inheritdoc/>
    public override Value this[int index]
    {
        get
        {
            if (index < 0 || index >= Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return children[index].Value;
        }
    }

    /// <inheritdoc/>
    public override bool Equals(object obj)
    {
        return obj is ListValue other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(ListValue other)
    {
        return ReferenceEquals(this, other) || other is not null && children.SequenceEqual(other.children);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var element in children)
        {
            hash.Add(element);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"[{string.Join(",", children)}]";
    }

    /// <inheritdoc/>
    public override IEnumerator<Value> GetEnumerator()
    {
        return children.Select(e => e.Value).GetEnumerator();
    }
}
