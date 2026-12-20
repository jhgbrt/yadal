## Why

Explore whether the existing browser playground's Yadal and SQLite stack can preserve a database across reloads, and support a portable backup, without a server.

## Change

Add an opt-in, isolated persistence experiment to the playground. It saves closed SQLite database snapshots to browser OPFS, exports and validates imports, and excludes concurrent tabs using Web Locks. Existing runnable examples continue to use fresh in-memory databases.

This changes no library API, provider behavior, mapper, trimming annotation or NuGet dependency. Only the playground runs the experiment, using its existing browser SQLite provider. It does not attempt a live OPFS SQLite VFS, automatic persistence of arbitrary snippets, or production finance storage. Document the feature in release notes.
