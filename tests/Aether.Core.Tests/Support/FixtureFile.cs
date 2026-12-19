using System.Runtime.CompilerServices;

namespace Aether.Core.Tests.Support;

/// <summary>A file under Fixtures/, which the build copies next to the tests.</summary>
internal static class FixtureFile
{
    /// <summary>The lines of <paramref name="name"/>, a message each in a .jsonl capture.</summary>
    public static string[] Lines(string name) => File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    /// <summary>A file of the repository by its path from the root, for a test in this project's directory.</summary>
    public static string InRepository(string path, [CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine("../..", path), Path.GetDirectoryName(source)!);
}
