using System.Text;

namespace Net.Code.ADONet.Site;

/// <summary>
/// The agent guide outside the site: the Claude Code skill <c>yadal</c> and the <c>AGENTS.md</c> in the NuGet
/// package. Both are generated from <c>docs/FOR_AGENTS.md</c>, with the links made absolute because they are read away
/// from the site, and checked in. A unit test fails when they are out of date.
/// </summary>
internal static class AgentSkill
{
    /// <summary>The skill, relative to the repository root.</summary>
    public const string SkillPath = "plugins/yadal/skills/yadal/SKILL.md";

    /// <summary>The guide that the package carries as <c>AGENTS.md</c>, relative to the repository root.</summary>
    public const string GuidePath = "Net.Code.ADONet/AgentGuide.md";

    /// <summary>The command, run from the repository root, that regenerates both files.</summary>
    public const string RegenerateCommand =
        "dotnet run --project Net.Code.ADONet.Site -- docs --skill " + SkillPath + " --guide " + GuidePath;

    /// <summary>
    /// When the skill applies. It names what an agent sees in the code, so the skill is loaded before the agent
    /// guesses (design decision D5 of the agent-docs change).
    /// </summary>
    public const string Description =
        "Use when writing, reviewing or fixing C# code that uses the Net.Code.ADONet library (yadal): code that " +
        "references Net.Code.ADONet, IDb, Db, db.Sql(, db.StoredProcedure(, [MapFromDataRecord], " +
        "AsEnumerable, the CRUD helpers or StartRecording, or a build with an ADONET001 to ADONET005 " +
        "diagnostic or a MappingException. Gives the 8.0 call for each task, the rules to follow, and the fix for " +
        "each error.";

    /// <summary>The skill: front matter, then the guide.</summary>
    public static string Skill(string docs) =>
        "---\nname: yadal\ndescription: \"" + Description + "\"\n---\n\n" + Guide(docs);

    /// <summary>
    /// The guide: <c>FOR_AGENTS.md</c> with every link into the site absolute, except links within the page, after a
    /// note that it is generated.
    /// </summary>
    public static string Guide(string docs)
    {
        docs = Path.GetFullPath(docs);
        var repository = Path.GetDirectoryName(docs)!;
        var config = SiteConfig.Load(Path.Combine(docs, SiteBuilder.ConfigFileName));
        var pages = SiteBuilder.LoadPages(docs, []);
        var page = pages[LlmsFiles.AgentGuide];
        var body = LlmsFiles.WithoutFrontMatter(LlmsFiles.Rewrite(page, pages, config, docs, repository, absolute: true)).Trim('\n')
            .Replace("](" + config.SiteUrl.TrimEnd('/') + "/" + LlmsFiles.AgentGuide + "#", "](#", StringComparison.Ordinal);
        return new StringBuilder()
            .Append("<!-- Generated from docs/").Append(LlmsFiles.AgentGuide).Append(" by: ").Append(RegenerateCommand)
            .Append(". Do not edit. -->\n\n")
            .Append(body)
            .Append('\n')
            .ToString();
    }

    /// <summary>Writes the skill, the guide, or both, creating folders as needed.</summary>
    public static void Write(string docs, string? skillPath, string? guidePath)
    {
        if (skillPath is not null)
        {
            Save(skillPath, Skill(docs));
        }

        if (guidePath is not null)
        {
            Save(guidePath, Guide(docs));
        }
    }

    private static void Save(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
