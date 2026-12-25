## Context

Version 7.2.0 reads rows in four ways (`dynamic`, `Func<dynamic,T>`, `Func<IDataRecord,T>`, reflection by type),
plus two `Select` overloads that repeat `AsEnumerable` for LINQ query syntax. Every async method has a variant
without a `CancellationToken`. The source generator (ADONET001 is its only diagnostic) emits a static
`<Type>Mapper.To<Type>(IDataRecord)` for each `[MapFromDataRecord]` type and does not require the type to be
`partial`. The library targets `netstandard2.1` and `net8.0`; package validation checks against 7.1.0.

The aim is one obvious path per operation, which helps both human and agent authors, and compile-time errors in
place of run-time mapping failures. See `proposal.md` for the full list of changes and `specs/` for the 8.0 behaviour.

## Goals / Non-Goals

**Goals:**
- Make the generated mapper the default way to read a type, found through `AsEnumerable<T>()`.
- Make the generic read methods AOT-safe.
- Ship in one 8.0.0 release with `strict-mapping-errors`, `sql-literal-analyzer`, `agent-docs` and
  `command-recording`.

**Non-Goals:** as listed in the proposal (generated CRUD metadata, stricter mapping errors, schema checking,
`WithParameters(object)`, `StoredProcedure`/`Connect`/`Disconnect`).

## Decisions

### D1. One release: 8.0.0, without a 7.3 transition
All breaks and the four companion changes ship together. The migration page lists each removed or changed member
and what to write instead; the agent docs (`agent-docs`) describe only the 8.0 API.
*Alternative:* a 7.3.0 with `[Obsolete]` on the removed members and an analyzer warning (ADONET003) on generic calls
with unannotated types, then 8.0.0. It gives callers compile-time warnings one release ahead, but costs a release
and transitional code for a library whose main consumer is its maintainer. Rejected (decided 2026-12-19).

### D2. A static abstract interface, not a mapper registry
`IMapFromDataRecord<T>` has `static abstract T Map(IDataRecord record)`. In 8.0, `AsEnumerable<T>() where T :
IMapFromDataRecord<T>` calls `T.Map(reader)`. A missing `[MapFromDataRecord]` then becomes a compile error.
*Alternative:* the generator registers each mapper in a `MapperRegistry<T>` through a module initializer, and the
unconstrained `AsEnumerable<T>()` uses the registered mapper when there is one. That works on `netstandard2.1` and
breaks nothing, but a missing mapper is still found only at run time, and the method must keep its
trimming/AOT annotations because of the reflection fallback. Rejected.
*Alternative:* keep `ProductMapper.ToProduct` as the only generated entry point. Rejected: it is the discoverability
problem this change solves.

### D3. Constrain the existing method names
C# does not let two overloads differ only in their constraints, so the unconstrained reflection methods cannot stay
next to the constrained ones. 8.0 adds the constraint to the existing names. A call with an unannotated type then
fails with CS0311 (CS0315 for a struct), and the migration page explains the two fixes: add `[MapFromDataRecord]` and `partial`, or pass a
mapping function.
*Alternative:* new names for the constrained methods (`AsEnumerableOf<T>`). Rejected: a second name is the extra path
this change removes.

### D4. Generated implementation only where the runtime supports it
The library is net8.0-only, so `IMapFromDataRecord<T>` is always present. The generator still adds the implementation
only when `compilation.SupportsRuntimeCapability(RuntimeCapability.VirtualStaticsInInterfaces)` is true, so that a
project that references the generator without a suitable runtime gets `<Type>Mapper` and no compile errors.

### D5. Explicit implementation, partial types only
The generator emits `partial record Product : IMapFromDataRecord<Product> { static Product
IMapFromDataRecord<Product>.Map(IDataRecord r) => ProductMapper.ToProduct(r); }`. The explicit implementation adds
nothing to the type's public surface and cannot clash with a member the user already declares. Adding an interface
needs `partial` on the type and on every containing type. If one is missing, **ADONET002** (Warning) names the type.
It stays a warning because `<Type>Mapper` is still generated and usable.

### D6. Merge the token overloads
Each pair becomes one method with `cancellationToken = default`. Existing calls compile unchanged; the binary break
is in the release notes. This applies to `IDb.ConnectAsync`, the `CommandBuilder` methods, the CRUD helpers and
`BulkCopyAsync`.

### D7. Drop netstandard2.1 in 8.0
The interface needs .NET 7 or later. `netstandard2.1` does not cover .NET Framework, only .NET Core 3.x (out of
support), Mono, Xamarin and Unity. Those consumers stay on 7.x. Dropping it also removes the `#if` branches and the
`System.ComponentModel.Annotations` dependency.

### D8. `Select` goes, including LINQ query syntax
`from p in db.Sql(sql) select …` uses `CommandBuilder.Select`. It duplicates `AsEnumerable(Func<…>)` and is rarely
used. The migration page points to `AsEnumerable(r => …)`.

### D9. Reflection stays inside the CRUD helpers
`SelectAll<T>`, `SelectOne<T>` and the other CRUD helpers keep their reflection mapping. The body of today's
unconstrained `AsEnumerable<T>()` becomes an internal method that they call. Their annotations are unchanged until
the later change that generates CRUD metadata.

### D10. Companion changes depend on this one
`strict-mapping-errors` adds column metadata to `IMapFromDataRecord<T>` and checks the reader schema before the
first row, `sql-literal-analyzer` adds
diagnostics next to ADONET002, `agent-docs` documents the 8.0 API. Implement this change first; archive each change in
the pull request that completes it, all before 8.0.0 is published.

## Providers and frameworks

Mapping does not depend on the provider: SQL Server, SQLite, Oracle, MySQL and PostgreSQL behave the same. The
generated `Map` delegates to the existing generated mapper. Its column names are fixed at compile time by the
attribute's `ColumnNamingConvention`, not by the provider's `DbConfig`: a type read on Oracle/DB2 (upper case) or
PostgreSQL (lower case) with multi-word columns must state that convention on the attribute, or use a mapping
function. This is how the generator already worked in 7.x. Multi-result sets work wherever the provider returns several result sets.
This excludes Oracle without ref cursors, as today; the integration tests cover the providers that support it.

## Per-row cost

`T.Map(reader)` through a constrained generic needs no reflection and no delegate. Value types get specialized code.
Reference types use shared generic code with a runtime type lookup per call, which is cheaper than today's reflection
mapper and close to calling `ProductMapper.ToProduct` directly. The generated mapper still looks up column ordinals
by name on every row. This change keeps that behaviour. Caching ordinals per reader can come later as a `static
virtual` member with a default implementation, which is not a breaking change.

## Risks / Trade-offs

- [Consumers on Unity, Mono or .NET Core 3.x are left on 7.x] → state it in the 8.0 notes; fix only security issues
  on 7.x after 8.0.
- [Upgrading breaks every call with an unannotated type, with no warning ahead] → accepted with D1; CS0311/CS0315 points at
  each call, the migration page gives the fix, and an agent can apply it across a codebase.
- [Types from other assemblies cannot carry the attribute] → `AsEnumerable(Func<IDataRecord,T>)` stays for any type.
  The migration page shows the pattern.
- [Removing `dynamic` breaks quick scripts and exploration] → accepted. `AsReader` and a mapping lambda cover the
  same need with types.
- [A missing `partial` silently means no interface] → ADONET002 makes it visible.

## Migration Plan

1. Implement this change, then the companion changes, on master; version 8.0.0.
2. Use a local or CI build of 8.0.0 in the maintainer's own projects before publishing.
3. Package validation: no baseline for 8.0.0 (or 7.2.0 with a reviewed `CompatibilitySuppressions.xml`); after
   release, set the baseline to 8.0.0.
   *Chosen (task 1.2): no baseline.* `EnablePackageValidation` stays on, so the package is still checked on its own
   (for example its target frameworks), but `PackageValidationBaselineVersion` is removed. A 7.2.0 baseline would need
   a suppression for every removed and merged member and for the dropped `netstandard2.1` target: a long file that
   records breaks the release notes and the migration page already list, and that is deleted when the baseline moves
   to 8.0.0. `dotnet pack` succeeds and the package holds only `lib/net8.0`.

Rollback: consumers stay on 7.2.x. No data or schema is involved.

## Open Questions

- Should 8.0 go through a public preview on nuget.org, or only local and CI builds before release? Decided
  (2026-12-19): publish 8.0.0-preview.1 first, so users can try the migration; then 8.0.0.
