## Design

The opt-in panel uses the playground's linked Microsoft.Data.Sqlite and Yadal with a file in the WASM virtual filesystem. After connections close, an async browser file API stores a complete snapshot in OPFS. Restore loads it on opening the panel. Export downloads the SQLite file; import checks integrity and the expected schema before replacing it. A held Web Lock prevents competing tabs from overwriting snapshots. A failed save restores the previous working file.

This is not a direct SQLite OPFS VFS: whole-file copies and main-thread SQLite execution limit its scale. OPFS and Web Locks availability, storage quotas, site-data deletion and private browsing affect persistence. The browser's origin scopes storage, and no data is uploaded by this panel. The design is experimental and has not established crash consistency or suitability for finance.

No change to the library, SQL Server, PostgreSQL, Oracle, MySQL or desktop SQLite behavior; source-generated mappers, reflection, per-row allocations and AOT annotations are unaffected. The playground remains .NET 11; supported library target frameworks are unchanged.
