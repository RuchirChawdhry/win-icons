using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinIcons.Core;

[TestClass]
public sealed class CollectionTests
{
    [TestMethod]
    [DataRow(0x41, false)]
    [DataRow(0x3A9, false)]
    [DataRow(0x4E00, false)]
    [DataRow(0x39, false)]
    [DataRow(0xFE0F, false)]
    [DataRow(0xE721, true)]
    [DataRow(0x2192, true)]
    [DataRow(0x20B9, true)]
    [DataRow(0x1F600, true)]
    public void OnlySymbolsAndPrivateUseGlyphsAreIndexed(int code, bool expected) =>
        Assert.AreEqual(expected, IconCollections.IsSymbol(code));

    private static readonly Group[] Library =
    [
        new(new("Segoe Fluent Icons", Kind.Font), [Mark.Glyph(0xE721, "Search"), Mark.Glyph(0xE999, "Other")]),
        new(new("Other Font", Kind.Font), [Mark.Glyph(0xE721, "Other")]),
        new(new("PIFMGR.DLL.mun", Kind.Module), [new("#1", "One", ResourceId: 1), new("#999", "Other", ResourceId: 999)]),
        new(new("pifmgr.dll", Kind.Module), [new("#1", "One", ResourceId: 1)]),
        new(new("other.dll", Kind.Module), [new("#1", "One", ResourceId: 1)])
    ];

    [TestMethod]
    public void CuratedUsesExactIdentitiesAndDeduplicatesResourcePacks()
    {
        var all = IconCollections.SelectGroups(Library, Scope.Curated, CuratedFilter.All);
        var essential = IconCollections.SelectGroups(Library, Scope.Curated, CuratedFilter.EssentialUI);
        var classic = IconCollections.SelectGroups(Library, Scope.Curated, CuratedFilter.Classic);
        Assert.AreEqual(2, new Results(all).Count);
        Assert.AreEqual("Search", new Results(essential).Read().Single().Mark.Name);
        Assert.AreEqual("#1", new Results(classic).Read().Single().Mark.Code);
        Assert.AreEqual(0, Results.Find(all, Scope.Curated, null, "U+E999", new HashSet<string>()).Count);
    }

    [TestMethod]
    public void NostalgiaIncludesUncuratedResourcesFromHistoricalLibraries()
    {
        var groups = IconCollections.SelectGroups(Library, Scope.Nostalgia, CuratedFilter.All);
        Assert.AreEqual(2, groups.Length);
        Assert.AreEqual(1, Results.Find(groups, Scope.Nostalgia, null, "#999", new HashSet<string>()).Count);
    }
}
