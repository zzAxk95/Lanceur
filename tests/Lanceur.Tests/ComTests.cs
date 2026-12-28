using System.IO;

namespace Lanceur.Tests;

[TestClass]
public class ComTests
{
    private readonly object _files = Com.Create("Scripting.FileSystemObject");

    [TestMethod]
    public void ReturnsValue() => Assert.AreEqual("b.txt", Com.Call(_files, "GetFileName", @"C:\a\b.txt"));

    [TestMethod]
    public void KeepsOriginalError() => Assert.ThrowsExactly<FileNotFoundException>(() => Com.Call(_files, "GetFile", @"C:\n'existe pas.txt"));
}