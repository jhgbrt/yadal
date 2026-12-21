using CoCreative.DocSite;

// Builds the documentation site from docs/ (kit site runs it): <docs folder> <output folder> [--keep <folder>]... [--version <version>].
// Writes the agent skill and the guide packed as AGENTS.md: docs --skill <path> --guide <path> (agentGuide.command in docs/site.json).
return DocSite.Run(args);
