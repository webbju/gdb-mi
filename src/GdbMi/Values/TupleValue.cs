namespace GdbMi.Values;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

/// <summary>
/// <c>TupleValue</c> is a keyed collection of <c>Result</c> objects.
/// </summary>
/// <remarks>
/// <para>Indexing and enumeration yield the <seealso cref="Value"/> of each result; use <see cref="Children"/> to access variable names.</para>
/// <see href="https://sourceware.org/gdb/onlinedocs/gdb/GDB_002fMI-Output-Syntax.html#GDB_002fMI-Output-Syntax"/>
/// </remarks>
public class TupleValue : Value, IEquatable<TupleValue>
{
    private readonly IReadOnlyList<Result> children;

    private readonly IReadOnlyDictionary<string, Result> lookup;

    /// <summary>
    /// Constructs <c>TupleValue</c> with specified results.
    /// </summary>
    /// <param name="results">Results used to initialise underlying collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> or one of its entries is null.</exception>
    /// <remarks>
    /// GDB can emit duplicate keys (see <c>*stopped</c> records with repeated <c>reason</c> fields). The right-most (latest) occurrence of a key wins, and the key takes the position of that occurrence.
    /// </remarks>
    public TupleValue(IEnumerable<Result> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var distinct = new Dictionary<string, Result>(StringComparer.Ordinal);

        var ordered = new List<Result>();

        foreach (Result result in results)
        {
            ArgumentNullException.ThrowIfNull(result, nameof(results));

            if (distinct.Remove(result.Variable, out Result previous))
            {
                ordered.Remove(previous);
            }

            distinct[result.Variable] = result;

            ordered.Add(result);
        }

        this.children = new ReadOnlyCollection<Result>(ordered);

        lookup = new ReadOnlyDictionary<string, Result>(distinct);
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    protected TupleValue()
        : this(Array.Empty<Result>())
    {
    }

    /// <summary>
    /// Constructor which clones an existing <c>TupleValue</c>.
    /// </summary>
    /// <remarks>This constructor reuses existing collections. It does not deep copy.</remarks>
    /// <param name="tuple"><c>TupleValue</c> to clone.</param>
    protected TupleValue(TupleValue tuple)
    {
        ArgumentNullException.ThrowIfNull(tuple);

        children = tuple.children;

        lookup = tuple.lookup;
    }

    /// <summary>
    /// Gets the results of this tuple, in output order.
    /// </summary>
    public IReadOnlyList<Result> Children
    {
        get => children;
    }

    /// <inheritdoc/>
    public override int Count
    {
        get => children.Count;
    }

    /// <inheritdoc/>
    public override Value this[string key]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(key);

            return lookup[key].Value;
        }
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
    public override bool TryGetValue(string key, [MaybeNullWhen(false)] out Value value)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (lookup.TryGetValue(key, out Result result))
        {
            value = result.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <inheritdoc/>
    public override bool Equals(object obj)
    {
        return obj is TupleValue other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(TupleValue other)
    {
        return ReferenceEquals(this, other) || other is not null && children.SequenceEqual(other.children);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var result in children)
        {
            hash.Add(result);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{{{string.Join(",", children)}}}";
    }

    /// <inheritdoc/>
    public override IEnumerator<Value> GetEnumerator()
    {
        return children.Select(r => r.Value).GetEnumerator();
    }
}
