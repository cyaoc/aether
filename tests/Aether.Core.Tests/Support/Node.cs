using System.Diagnostics;

namespace Aether.Core.Tests.Support;

/// <summary>Node, which runs the design packages' tools and scripts for the tests and tells on its standard output.</summary>
internal static class Node
{
    public static Process Start(params string[] arguments)
    {
        var start = new ProcessStartInfo("node") { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return Process.Start(start)!;
    }
}
