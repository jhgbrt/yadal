#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Net.Code.ADONet.Tests.Unit.Playground;

/// <summary>
/// The playground's vendored CodeMirror bundle (openspec/specs/playground, requirement "Editor bundle"): the
/// bundle and its licences are committed, and the versions in the bundle are the pinned ones.
/// </summary>
public sealed partial class PlaygroundEditorBundleTests
{
    private static readonly string Root = RepositoryRoot();
    private static readonly string Tools = Path.Combine(Root, "tools", "playground-editor");
    private static readonly string Bundle = Path.Combine(Root, "Net.Code.ADONet.Playground", "wwwroot", "lib", "codemirror");

    [Test]
    public async Task BundleAndLicences_AreCommitted()
    {
        await Assert.That(File.Exists(Path.Combine(Bundle, "editor.js"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Bundle, "LICENSES.txt"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Tools, "package-lock.json"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(Tools, "build.sh"))).IsTrue();
    }

    [Test]
    public async Task PackageJson_PinsExactVersions_OfCodeMirrorAndEsbuild()
    {
        var dependencies = Dependencies("dependencies");
        var development = Dependencies("devDependencies");

        await Assert.That(dependencies.Keys).Contains("@codemirror/legacy-modes");
        await Assert.That(dependencies.Keys).Contains("@codemirror/view");
        await Assert.That(development.Keys).Contains("esbuild");
        foreach (var package in dependencies.Concat(development))
        {
            await Assert.That(package.Value).Matches(@"^\d+\.\d+\.\d+$");
        }
    }

    [Test]
    public async Task Bundle_NamesThePinnedVersions_OfEveryDirectDependency()
    {
        var bundled = BundledPackages();

        foreach (var package in Dependencies("dependencies"))
        {
            await Assert.That(bundled.TryGetValue(package.Key, out var version) && version == package.Value).IsTrue().Because($"{package.Key}@{package.Value} is not in the bundle");
        }
        await Assert.That(bundled.Keys).DoesNotContain("esbuild");
    }

    [Test]
    public async Task Bundle_MatchesTheLockFile_AndEveryPackageHasItsMitLicence()
    {
        using var lockFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(Tools, "package-lock.json")));
        var locked = lockFile.RootElement.GetProperty("packages");
        var licences = File.ReadAllText(Path.Combine(Bundle, "LICENSES.txt"));

        foreach (var (name, version) in BundledPackages())
        {
            var entry = locked.GetProperty("node_modules/" + name);
            await Assert.That(entry.GetProperty("version").GetString()).IsEqualTo(version);
            await Assert.That(entry.GetProperty("license").GetString()).IsEqualTo("MIT");
            await Assert.That(licences).Contains($"{name}@{version} (MIT)", StringComparison.Ordinal);
        }
    }

    private static Dictionary<string, string> BundledPackages()
    {
        using var reader = new StreamReader(Path.Combine(Bundle, "editor.js"));
        var banner = reader.ReadLine() + "\n" + reader.ReadLine();
        var match = Packages().Match(banner);
        if (!match.Success) Assert.Fail("The bundle doesn't start with its package list.");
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
