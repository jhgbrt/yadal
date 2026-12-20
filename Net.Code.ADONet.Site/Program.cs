using Net.Code.ADONet.Site;

// Usage: dotnet run --project Net.Code.ADONet.Site -- <docs folder> [<output folder>] [--keep <folder>]... [--version <version>] [--skill <path>] [--guide <path>]
// --version: the latest version on nuget.org (tools/build-site.sh asks nuget.org), shown on the site.
// With an output folder, builds the documentation site and exits with 1 when any page or link has a problem.
// --skill writes the Claude Code skill and --guide the guide packed as AGENTS.md, both from <docs folder>/FOR_AGENTS.md
// (see AgentSkill.RegenerateCommand).
const string usage = "Usage: Net.Code.ADONet.Site <docs folder> [<output folder>] [--keep <folder>]... [--version <version>] [--skill <path>] [--guide <path>]";

var positional = new List<string>();
var keep = new List<string>();
string? version = null;
string? skill = null;
string? guide = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--keep" when i + 1 < args.Length:
            keep.Add(args[++i]);
            break;
        case "--version" when i + 1 < args.Length:
            version = args[++i];
            break;
        case "--skill" when i + 1 < args.Length:
            skill = args[++i];
            break;
        case "--guide" when i + 1 < args.Length:
            guide = args[++i];
            break;
        case var arg when !arg.StartsWith("--", StringComparison.Ordinal) && positional.Count < 2:
            positional.Add(arg);
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            Console.Error.WriteLine(usage);
            return 2;
    }
}

if (positional.Count == 0 || (positional.Count == 1 && skill is null && guide is null))
{
    Console.Error.WriteLine(usage);
    return 2;
}

if (skill is not null || guide is not null)
{
    AgentSkill.Write(positional[0], skill, guide);
    foreach (var path in new[] { skill, guide }.OfType<string>())
    {
        Console.WriteLine($"Wrote {path}.");
    }
}

if (positional.Count < 2)
{
    return 0;
}

var result = SiteBuilder.Build(positional[0], positional[1], keep, version);
foreach (var error in result.Errors)
{
    Console.Error.WriteLine("error: " + error);
}

Console.WriteLine($"{result.PageCount} pages, {result.Errors.Count} errors.");
return result.Errors.Count == 0 ? 0 : 1;
