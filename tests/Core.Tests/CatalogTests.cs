using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinIcons.Core;

[TestClass]
public sealed class CatalogTests
{
    private static readonly Source Icons = new("Segoe Fluent Icons", Kind.Font);
    private static readonly Group[] Data = [
        new(Icons, [Mark.Glyph(0xE701, "Wifi", "wireless network"), Mark.Glyph(0xE702, "Bluetooth")]),
        new(new("sample.dll", Kind.Module), [new("#7", "Icon 7"), new("#70", "Icon 70")]),
        new(new("Emoji", Kind.Font), [Mark.Glyph(0x1F600, "Grinning face")])
    ];
    private static Results Find(string query) => Results.Find(Data, Scope.All, null, query, new HashSet<string>());

    [TestMethod]
    [DataRow("fluent WIRELESS", "U+E701")]
    [DataRow("u+e702", "U+E702")]
    [DataRow("U+01F600", "U+1F600")]
    [DataRow("Segoe U+E701 wireless", "U+E701")]
    [DataRow("😀", "U+1F600")]
    [DataRow("sample #7", "#7")]
    public void MatchesBothSourceAndSymbol(string query, string code) =>
        Assert.AreEqual(code, Find(query).Read().Single().Mark.Code);

    [TestMethod]
    public void PagingCrossesGroupBoundaries() =>
        CollectionAssert.AreEqual(new[] { "U+E702", "#7", "#70" },
            Find("").Read(1).Take(3).Select(h => h.Mark.Code).ToArray());

    [TestMethod]
    public void FavoritesUseSourceIdentity()
    {
        var favorite = Find("").Read().First();
        var copy = new Group(new("Another", Kind.Font), Data[0].Items);
        var matches = Results.Find([.. Data, copy], Scope.Favorites, null, "", new HashSet<string> { favorite.Key });
        Assert.AreEqual(favorite, matches.Read().Single());
    }

    [TestMethod]
    public void ScopeAndSourceIntersect() =>
        Assert.AreEqual(0, Results.Find(Data, Scope.Modules, Icons.Id, "", new HashSet<string>()).Count);
}
