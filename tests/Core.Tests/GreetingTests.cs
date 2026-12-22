using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinIcons.Core;

[TestClass]
public sealed class GreetingTests
{
    [TestMethod]
    [DataRow("  Ada ", "Hello, Ada!")]
    [DataRow(" ", "Hello!")]
    public void FormatsGreeting(string input, string expected) =>
        Assert.AreEqual(expected, Greeting.For(input));
}
