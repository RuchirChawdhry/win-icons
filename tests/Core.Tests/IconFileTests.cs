using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinIcons.Core;

[TestClass]
public sealed class IconFileTests
{
    [TestMethod]
    public void DirectoryReferencesEachPayload()
    {
        var ico = IconFile.Pack([(16, [1, 2, 3]), (256, [4, 5])]);
        Assert.AreEqual(2, (int)BitConverter.ToUInt16(ico, 4));
        Assert.AreEqual(16, (int)ico[6]);
        Assert.AreEqual(0, (int)ico[22]);
        Assert.AreEqual(38, BitConverter.ToInt32(ico, 18));
        Assert.AreEqual(41, BitConverter.ToInt32(ico, 34));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, ico[38..]);
    }
}
