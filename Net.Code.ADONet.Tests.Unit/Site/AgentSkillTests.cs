#nullable enable

using System;
using System.IO;
using System.Text.Json;
using Net.Code.ADONet.Site;

namespace Net.Code.ADONet.Tests.Unit.Site;

/// <summary>
/// The Claude Code skill (<c>plugins/yadal/skills/yadal/SKILL.md</c>) and the guide packed as <c>AGENTS.md</c> are
/// generated from <c>docs/FOR_AGENTS.md</c> and checked in. These tests fail when they are out of date, and when the
/// plugin version differs from the package version.
/// </summary>
public sealed class AgentSkillTests
{
    private static readonly string Repository = FindRepository();

    [Test]
    public async Task Skill_IsUpToDate()
    {
        var expected = AgentSkill.Skill(Path.Combine(Repository, "docs"));
        var actual = File.ReadAllText(Path.Combine(Repository, AgentSkill.SkillPath));

        await Assert.That(Normalize(expected) == Normalize(actual)).IsTrue().Because($"{AgentSkill.SkillPath} is out of date. Regenerate it with: {AgentSkill.RegenerateCommand}");
    }

    [Test]
    public async Task PackageGuide_IsUpToDate_AndIsTheSkillBody()
    {
        var docs = Path.Combine(Repository, "docs");
        var actual = File.ReadAllText(Path.Combine(Repository, AgentSkill.GuidePath));

        await Assert.That(Normalize(AgentSkill.Guide(docs)) == Normalize(actual)).IsTrue().Because($"{AgentSkill.GuidePath} is out of date. Regenerate it with: {AgentSkill.RegenerateCommand}");
        await Assert.That(Normalize(AgentSkill.Skill(docs))).EndsWith(Normalize(actual));
    }

    [Test]
    public async Task Skill_HasFrontMatter_AndAbsoluteLinks()
    {
        var skill = Normalize(AgentSkill.Skill(Path.Combine(Repository, "docs")));

        await Assert.That(skill).StartsWith("---\nname: yadal\ndescription: \"");
        await Assert.That(skill[..skill.IndexOf("\n---\n", 4, StringComparison.Ordinal)]).Contains("[MapFromDataRecord]");
        await Assert.That(skill).Contains("](https://jhgbrt.github.io/yadal/READING.md)");
        await Assert.That(skill).DoesNotContain("](READING.md)");
    }

    [Test]
    public async Task Plugin_HasNoVersion_SoEveryCommitIsAnUpdate()
    {
        // The package version lives in Directory.Build.props and kit release changes only that; a version here would
        // fall behind. Without one, Claude Code takes the commit as the plugin's version.
        using var plugin = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository, "plugins", "yadal", ".claude-plugin", "plugin.json")));

        await Assert.That(plugin.RootElement.TryGetProperty("version", out _)).IsFalse();
    }

    [Test]
    public async Task Marketplace_ListsThePlugin()
    {
        using var marketplace = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository, ".claude-plugin", "marketplace.json")));
        var plugin = await Assert.That(marketplace.RootElement.GetProperty("plugins").EnumerateArray()).HasSingleItem();

        await Assert.That(plugin.GetProperty("name").GetString()).IsEqualTo("yadal");
        var source = plugin.GetProperty("source").GetString()!;
        await Assert.That(File.Exists(Path.Combine(Repository, source, ".claude-plugin", "plugin.json"))).IsTrue().Because(source);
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
