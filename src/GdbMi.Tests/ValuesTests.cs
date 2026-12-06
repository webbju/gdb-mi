namespace GdbMi.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using GdbMi.Values;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class ValuesTests
{
    [TestMethod]
    public void TestValueTypes()
    {
        var emptyValues = new List<Value>();
        var emptyResults = new List<Result>();

        Assert.IsInstanceOfType(new ConstValue("value"), typeof(Value));
        Assert.IsInstanceOfType(new TupleValue(emptyResults), typeof(Value));
        Assert.IsInstanceOfType(new ListValue(emptyValues), typeof(Value));
        Assert.IsInstanceOfType(new ListValue(emptyResults), typeof(Value));

        Assert.ThrowsExactly<ArgumentNullException>(() => new ConstValue(null), "value must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new TupleValue(null), "results must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListValue((IEnumerable<Value>)null), "values must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListValue((IEnumerable<Result>)null), "results must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListValue((IEnumerable<ListElement>)null), "elements must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListValue([(ListElement)null]), "elements must not contain null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new TupleValue([null]), "results must not contain null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListValue([(Value)null]), "values must not contain null");

        Assert.ThrowsExactly<ArgumentException>(() => new Result("", new ConstValue("value")), "variable must be non-empty");
        Assert.ThrowsExactly<ArgumentException>(() => new Result(" ", new ConstValue("value")), "variable must be non-whitespace");
        Assert.ThrowsExactly<ArgumentNullException>(() => new Result(null, new ConstValue("value")), "variable must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new Result("variable", null), "value must be non-null");
    }

    [TestMethod]
    public void TestResultEquality()
    {
        Assert.AreEqual(new Result("a", new ConstValue("1")), new Result("a", new ConstValue("1")));
        Assert.AreEqual(new Result("a", new ConstValue("1")).GetHashCode(), new Result("a", new ConstValue("1")).GetHashCode());
        Assert.AreNotEqual(new Result("a", new ConstValue("1")), new Result("b", new ConstValue("1")));
        Assert.AreNotEqual(new Result("a", new ConstValue("1")), new Result("a", new ConstValue("2")));
    }

    [TestMethod]
    public void TestTupleValue()
    {
        var tuple = new TupleValue([new Result("a", new ConstValue("1")), new Result("b", new ConstValue("2"))]);

        Assert.HasCount(2, tuple);
        Assert.AreEqual(new ConstValue("1"), tuple["a"]);
        Assert.AreEqual(new ConstValue("2"), tuple[1]);
        Assert.AreSequenceEqual([new ConstValue("1"), new ConstValue("2")], tuple, "enumeration yields values, consistent with the indexer");
        Assert.AreEqual(new Result("a", new ConstValue("1")), tuple.Children[0]);
        Assert.AreEqual(new Result("b", new ConstValue("2")), tuple.Children[1]);
    }

    [TestMethod]
    public void TestTupleValueEquality()
    {
        var ab = new TupleValue([new Result("a", new ConstValue("1")), new Result("b", new ConstValue("2"))]);
        var a = new TupleValue([new Result("a", new ConstValue("1"))]);

        Assert.AreEqual(ab, new TupleValue([new Result("a", new ConstValue("1")), new Result("b", new ConstValue("2"))]));
        Assert.AreNotEqual(ab, a, "longer tuple must not equal its prefix");
        Assert.AreNotEqual(a, ab, "shorter tuple must not equal a longer one");
        Assert.AreNotEqual(ab, new TupleValue([new Result("b", new ConstValue("2")), new Result("a", new ConstValue("1"))]), "order is significant");
    }

    [TestMethod]
    public void TestListValue()
    {
        var values = new ListValue([new ConstValue("1"), new ConstValue("2")]);
        Assert.DoesNotContain(e => e.IsResult, values.Children);
        Assert.AreEqual("[\"1\",\"2\"]", values.ToString());

        var results = new ListValue([new Result("x", new ConstValue("1")), new Result("x", new ConstValue("2"))]);
        Assert.IsTrue(results.Children.All(e => e.IsResult));
        Assert.AreSequenceEqual([new ConstValue("1"), new ConstValue("2")], results);
        Assert.AreEqual(new Result("x", new ConstValue("2")), results.Children[1].ToResult());
        Assert.AreEqual("[x=\"1\",x=\"2\"]", results.ToString());

        Assert.AreNotEqual<Value>(values, results, "a list of results does not equal a list of its values");
        Assert.AreEqual(results, new ListValue([new Result("x", new ConstValue("1")), new Result("x", new ConstValue("2"))]));

        var mixed = new ListValue([new ListElement(new ConstValue("1")), new ListElement("x", new ConstValue("2"))]);
        Assert.AreSequenceEqual([new ConstValue("1"), new ConstValue("2")], mixed);
        Assert.AreEqual("[\"1\",x=\"2\"]", mixed.ToString(), "names are preserved in mixed lists");
    }

    [TestMethod]
    public void TestListElement()
    {
        Assert.IsNull(new ListElement(new ConstValue("1")).Variable);
        Assert.IsNull(new ListElement("", new ConstValue("1")).Variable, "empty variable means unnamed");
        Assert.AreEqual(new ListElement(new ConstValue("1")), new ListElement(null, new ConstValue("1")));
        Assert.AreEqual(new ListElement(new Result("x", new ConstValue("1"))), new ListElement("x", new ConstValue("1")));
        Assert.AreNotEqual(new ListElement(new ConstValue("1")), new ListElement("x", new ConstValue("1")));

        Assert.ThrowsExactly<InvalidOperationException>(() => new ListElement(new ConstValue("1")).ToResult(), "unnamed element is not a result");
        Assert.ThrowsExactly<ArgumentException>(() => new ListElement(" ", new ConstValue("1")), "variable must be non-whitespace");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListElement((Value)null), "value must be non-null");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ListElement((Result)null), "result must be non-null");
    }
}
