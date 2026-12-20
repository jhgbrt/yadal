## Why

Let readers explore an existing SQLite database in the playground without the storage experiment's schema or lock.

## Change

Add a local file picker that validates and copies a selected database to `/finance.db` in the browser's transient filesystem for snippets. The copy is not persisted or sent to a server. Selecting an invalid file leaves the previous copy usable. Snippets can modify their copy; the original file is not changed. SQLite WAL databases must first be exported as a complete standalone database. This affects the playground only, with no public API, provider, target framework, mapper, trimming or package changes. Update release notes.
