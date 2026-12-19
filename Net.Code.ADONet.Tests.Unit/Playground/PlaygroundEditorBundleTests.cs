#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.Playground;

/// <summary>
/// The playground's vendored CodeMirror bundle (openspec/changes/browser-playground, requirement "Editor bundle"): the
/// bundle and its licences are committed, and the versions in the bundle are the pinned ones.
/// </summary>
public sealed partial class PlaygroundEditorBundleTests
{
    private static readonly string Root = RepositoryRoot();
    private static readonly string Tools = Path.Combine(Root, "tools", "playground-editor");
    private static readonly string Bundle = Path.Combine(Root, "Net.Code.ADONet.Playground", "wwwroot", "lib", "codemirror");

    [Fact]
    public void BundleAndLicences_AreCommitted()
    {
        Assert.True(File.Exists(Path.Combine(Bundle, "editor.js")));
        Assert.True(File.Exists(Path.Combine(Bundle, "LICENSES.txt")));
        Assert.True(File.Exists(Path.Combine(Tools, "package-lock.json")));
        Assert.True(File.Exists(Path.Combine(Tools, "build.sh")));
    }

    [Fact]
    public void PackageJson_PinsExactVersions_OfCodeMirrorAndEsbuild()
    {
        var dependencies = Dependencies("dependencies");
        var development = Dependencies("devDependencies");

        Assert.Contains("@codemirror/legacy-modes", dependencies.Keys);
        Assert.Contains("@codemirror/view", dependencies.Keys);
        Assert.Contains("esbuild", development.Keys);
        Assert.All(dependencies.Concat(development), package => Assert.Matches(@"^\d+\.\d+\.\d+$", package.Value));
    }

    [Fact]
    public void Bundle_NamesThePinnedVersions_OfEveryDirectDependency()
    {
        var bundled = BundledPackages();

        Assert.All(Dependencies("dependencies"), package =>
            Assert.True(bundled.TryGetValue(package.Key, out var version) && version == package.Value, $"{package.Key}@{package.Value} is not in the bundle"));
        Assert.DoesNotContain("esbuild", bundled.Keys);
    }

    [Fact]
    public void Bundle_MatchesTheLockFile_AndEveryPackageHasItsMitLicence()
    {
        using var lockFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(Tools, "package-lock.json")));
        var locked = lockFile.RootElement.GetProperty("packages");
        var licences = File.ReadAllText(Path.Combine(Bundle, "LICENSES.txt"));

        foreach (var (name, version) in BundledPackages())
        {
            var entry = locked.GetProperty("node_modules/" + name);
            Assert.Equal(version, entry.GetProperty("version").GetString());
            Assert.Equal("MIT", entry.GetProperty("license").GetString());
            Assert.Contains($"{name}@{version} (MIT)", licences, StringComparison.Ordinal);
        }
    }

    private static Dictionary<string, string> BundledPackages()
    {
        using var reader = new StreamReader(Path.Combine(Bundle, "editor.js"));
        var banner = reader.ReadLine() + "\n" + reader.ReadLine();
        var match = Packages().Match(banner);
        Assert.True(match.Success, "The bundle doesn't start with its package list.");
        return match.Groups["list"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => (Name: item[..item.LastIndexOf('@')], Version: item[(item.LastIndexOf('@') + 1)..]))
            .ToDictionary(item => item.Name, item => item.Version, StringComparer.Ordinal);
    }

    private static Dictionary<string, string> Dependencies(string section)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Tools, "package.json")));
        return document.RootElement.GetProperty(section).EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Net.Code.ADONet.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root (Net.Code.ADONet.sln) not found.");
    }

    [GeneratedRegex(@"packages: (?<list>[^*]+) \*/")]
    private static partial Regex Packages();
}
