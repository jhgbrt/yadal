#nullable enable

using System;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using Net.Code.ADONet.Site;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.Site;

/// <summary>
/// The Claude Code skill (<c>plugins/yadal/skills/yadal/SKILL.md</c>) and the guide packed as <c>AGENTS.md</c> are
/// generated from <c>docs/FOR_AGENTS.md</c> and checked in. These tests fail when they are out of date, and when the
/// plugin version differs from the package version.
/// </summary>
public sealed class AgentSkillTests
{
    private static readonly string Repository = FindRepository();

    [Fact]
    public void Skill_IsUpToDate()
    {
        var expected = AgentSkill.Skill(Path.Combine(Repository, "docs"));
        var actual = File.ReadAllText(Path.Combine(Repository, AgentSkill.SkillPath));

        Assert.True(
            Normalize(expected) == Normalize(actual),
            $"{AgentSkill.SkillPath} is out of date. Regenerate it with: {AgentSkill.RegenerateCommand}");
    }

    [Fact]
    public void PackageGuide_IsUpToDate_AndIsTheSkillBody()
    {
        var docs = Path.Combine(Repository, "docs");
        var actual = File.ReadAllText(Path.Combine(Repository, AgentSkill.GuidePath));

        Assert.True(
            Normalize(AgentSkill.Guide(docs)) == Normalize(actual),
            $"{AgentSkill.GuidePath} is out of date. Regenerate it with: {AgentSkill.RegenerateCommand}");
        Assert.EndsWith(Normalize(actual), Normalize(AgentSkill.Skill(docs)));
    }

    [Fact]
    public void Skill_HasFrontMatter_AndAbsoluteLinks()
    {
        var skill = Normalize(AgentSkill.Skill(Path.Combine(Repository, "docs")));

        Assert.StartsWith("---\nname: yadal\ndescription: \"", skill);
        Assert.Contains("[MapFromDataRecord]", skill[..skill.IndexOf("\n---\n", 4, StringComparison.Ordinal)]);
        Assert.Contains("](https://jhgbrt.github.io/yadal/READING.md)", skill);
        Assert.DoesNotContain("](READING.md)", skill);
    }

    [Fact]
    public void PluginVersion_EqualsPackageVersion()
    {
        var project = XDocument.Load(Path.Combine(Repository, "Net.Code.ADONet", "Net.Code.ADONet.csproj"));
        var packageVersion = project.Root!.Element("PropertyGroup")!.Element("Version")!.Value;
        using var plugin = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository, "plugins", "yadal", ".claude-plugin", "plugin.json")));

        Assert.Equal(packageVersion, plugin.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public void Marketplace_ListsThePlugin()
    {
        using var marketplace = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository, ".claude-plugin", "marketplace.json")));
        var plugin = Assert.Single(marketplace.RootElement.GetProperty("plugins").EnumerateArray());

        Assert.Equal("yadal", plugin.GetProperty("name").GetString());
        var source = plugin.GetProperty("source").GetString()!;
        Assert.True(File.Exists(Path.Combine(Repository, source, ".claude-plugin", "plugin.json")), source);
    }

    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private static string FindRepository()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Net.Code.ADONet.sln")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root was not found above the test output folder.");
    }
}
