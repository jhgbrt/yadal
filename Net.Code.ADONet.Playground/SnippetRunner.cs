using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Playground;

/// <summary>What a run printed, and the exception it ended with, if any.</summary>
internal sealed record RunResult(string Output, Exception? Exception);

/// <summary>
/// Runs a compiled program in a collectible load context with the console redirected, in the invariant culture, as
/// DocumentationSnippetTests runs the examples. The program shares the page's thread: an endless loop hangs the page.
/// </summary>
internal static class SnippetRunner
{
    public static async Task<RunResult> RunAsync(byte[] image)
    {
        var context = new AssemblyLoadContext("Playground", isCollectible: true);
        var original = Console.Out;
        var culture = CultureInfo.CurrentCulture;
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Exception? failure = null;
        Console.SetOut(output);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var entry = context.LoadFromStream(new MemoryStream(image)).EntryPoint
                ?? throw new InvalidOperationException("The program has no entry point.");
            var result = entry.Invoke(null, entry.GetParameters().Length == 0 ? null : [Array.Empty<string>()]);
            if (result is Task task)
            {
                await task;
            }
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            failure = e.InnerException;
        }
        catch (Exception e)
        {
            failure = e;
        }
        finally
        {
            Console.SetOut(original);
            CultureInfo.CurrentCulture = culture;
            SqliteConnection.ClearAllPools();
            context.Unload();
        }

        return new RunResult(output.ToString(), failure);
    }
}
