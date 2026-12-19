## Context

`Net.Code.ADONet.SourceGenerators` (netstandard2.0, packed into `analyzers/dotnet/cs` of the main package) has the
`[MapFromDataRecord]` generator and its diagnostics (ADONET001; ADONET002 from `streamline-api-v8`). It already knows
how a type's column names are derived (`[Column]`, naming convention). Parameter names reach ADO.NET as given:
`WithParameter("id", …)` and `WithParameter("@id", …)` both work, and `WithParameters(obj)` uses the property names.
The provider, and so its parameter syntax, is known only at run time.

## Goals / Non-Goals

**Goals:** report the three mistakes on constant SQL, with zero false positives on the supported providers; share the
column naming logic with the generator.

**Non-Goals:** see the proposal.

## Decisions

### D1. A DiagnosticAnalyzer on the operation tree, in the existing analyzer assembly
Register for `OperationKind.Invocation`, start from invocations of `IDb.Sql(string)` and walk up through the parent
invocations whose receiver is the previous one, collecting the chain. Symbol checks use the `Net.Code.ADONet` types
resolved once per compilation (`CompilationStartAction`); if they are missing, the analyzer does nothing.
*Alternative:* a separate analyzer package. Rejected: one more package to version, for no gain.

### D2. A small SQL lexer, not a parser
A hand-written lexer that knows strings (`'…'` with `''`, PostgreSQL `E'…'` and Oracle `q'[…]'` quoting, dollar quotes `$$…$$`), quoted
identifiers, both comment forms, and the tokens the spec lists. For ADONET005 a second step finds the select list:
the tokens between the first top-level `SELECT` (after optional `DISTINCT`/`TOP (n)`/`ALL`) and the first top-level
`FROM` (or the end), split on top-level commas. Each item gives its name from `AS alias`, a trailing identifier
alias, or the last part of a dotted name; anything else makes the item unnamed and stops ADONET005.
*Alternative:* a full SQL parser (e.g. Microsoft.SqlServer.TransactSql.ScriptDom). Rejected: a dependency inside the
analyzer, and one dialect only.

### D3. Silence over guessing
Each rule bails out as soon as an input is unknown: non-constant SQL, an unknown parameter source, a chain split over
statements, `WITH`, `*`, an unnamed item, or several statements for ADONET005. ADONET003/004 still run on
multi-statement SQL, because declared variables are excluded.

### D4. Recognise both `@` and `:` parameters
Without the provider, both prefixes are candidates. The exclusions in the spec cover the non-parameter uses on the
supported providers: T-SQL variables and globals, MySQL user variables, PostgreSQL casts, assignments and array slices
(`a[1:n]`). Names are compared case-insensitively, so a difference only in case is not reported; a provider that
binds case-sensitively still fails at run time.

### D5. Column names from the generator's code
ADONET005 computes the mapped names with the same code the generator uses for `GetOrdinal`, so the two cannot
disagree. Select list names are compared case-insensitively, as `strict-mapping-errors` does at run time.

### D6. Diagnostic IDs
ADONET003, ADONET004, ADONET005, category `Net.Code.ADONet.Sql`, severity Warning, in
`AnalyzerReleases.Unshipped.md`. ADONET003 was the ID of a 7.3 transition warning that was never shipped.

### D7. Silence for SQL the lexer cannot read reliably
Some dialect features change where strings and comments end: MySQL backslash escapes (`\'`, `\"`) and `#` line
comments. The lexer does not model them, because they conflict with other dialects (`#temp` tables in T-SQL, `#` as
XOR in PostgreSQL). Instead the whole call is silent when the SQL contains `\'` or `\"`, or a `#` not followed by a
name. A `#name` that does not follow a table keyword (`FROM`, `INTO`, `JOIN`, …) may be a comment: ADONET003 skips
the rest of its line, and ADONET005 is silent when a select item name starts with `#`. Routine definitions (`CREATE
PROCEDURE`/`FUNCTION`/`TRIGGER`) declare their own parameters, so they are silent too. SQLite `$name` parameters are
not lexed; ADONET004 is silent when the SQL or a supplied name has one.
*Alternative:* a dialect setting per project. Rejected for now: more configuration for rare cases; silence costs only
a missed warning.

## Providers and frameworks

The analyzer runs in the compiler; the target framework of the consuming project does not matter. Provider behaviour
is covered by D4. A provider that uses positional `?` parameters (ODBC, OLE DB) produces no `@`/`:` tokens, so
ADONET003 stays silent. ADONET004 would report every supplied parameter, so it does not run when the SQL contains a
`?` outside strings and comments.

## Risks / Trade-offs

- [A valid SQL construct is mistaken for a parameter] → each exclusion in the spec has a test; any reported false
  positive becomes a test and an exclusion. Users can suppress the diagnostic per line.
- [Warnings-as-errors builds break on upgrade] → release notes; the diagnostics point at real defects in almost all
  cases.
- [Analyzer cost on large solutions] → it starts only at `IDb.Sql` invocations and lexes each constant once.

## Open Questions

- ADONET003 reports a MySQL user variable that an earlier command or the session sets and this SQL only reads
  (`SELECT @rownum`): from the text it cannot be told apart from a parameter that is not supplied. This is the one
  known exception to "no false positives". It is documented in `ANALYZERS.md` with the suppression; the alternative
  (never report a name MySQL could treat as a variable) would hide real missing parameters. Decided (2026-12-19): keep it
  as is, documented with the suppression.
