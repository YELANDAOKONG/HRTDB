# Engineering Standards

## General rules

- Prefer a small explicit surface over convenience APIs with hidden behavior.
- Keep core documentation (such as business documentation, architecture documentation, and this file) synchronized with material behavior changes.
- Runtime and exception text is plain English and contains no emoji.
- Output text sent to external systems, protocols, or persisted files uses explicit LF (`\n`) separators, never `Environment.NewLine` or `StringBuilder.AppendLine`, so it stays identical on every platform.
- All JSON, YAML, or TOML serialization must use PascalCase, never camelCase.
- Health data models use UTC for known instants and recurring dose times. Convert offset-bearing inputs without changing the instant, do not store a time zone, and never turn a date-only value into a midnight timestamp.
- Keep workspace content scans cancellable during directory traversal and line reads. A shortened page keeps complete entries and includes the continuation offset within the output budget.
- Host logs and diagnostics follow strict redaction rules: no credentials, no raw API keys, no secret request body content, and no secret file contents.
- Report low-level hook or transport failures by module/component, stage, and exception type. Keep potentially sensitive exception messages and request/response data out of diagnostics. Preserve lazy response body reads and dispose the transport body and all applied wrappers when the response closes.
- Comments explain constraints and intent rather than syntax.
- Do not leave commented-out production code.
- Do not add or modify dependencies without explicit authorization.
- Preserve configuration options as generic structured objects (such as JSON objects) in the core layer. Specific adapters or factories interpret their keys and validate their values.
- Use uniform validation rules for read-only configuration inputs (such as YAML/JSON), and report syntax failures with their position without quoting source content.
- Keep core contracts independent of the business engine and concrete adapters. The core layer owns settings and dispatch; adapters own endpoint defaults, credential references, authentication headers, and wire fields, and validate required response structures before mapping items.

## Breaking changes

- When a feature change may break existing behavior, prefer the direct breaking change over adding compatibility layers or retaining legacy behavior. This keeps technical debt low and the project maintainable as it evolves.
  Notify affected users of what changed, who is affected, and any upgrade steps.
- Keep database filenames and schema identifiers, including table and column names, free of version markers such as `_v1` or `_v2`, with the exception of EF Core migrations, which may retain them. Keep HTTP service routes, protocol headers, and fields free of API version markers such as `/v1` or `/v2`.

## Source organization

- File-scoped namespaces.
- Exactly one top-level type per file. Name C# source files `<TypeName>.cs`, with no extra dots before `.cs`.
- Folder path under the project root equals the namespace after the project name.
- Put top-level interfaces in an `Interfaces` folder within the feature that owns the contract.
- Using directives: System, then third-party dependencies, then project/internal namespaces, with a blank line between groups that are present.
- No top-level statements.
- Solution layout follows Visual Studio / Rider conventions: `.sln` at the repository root, project folders beside it, and tests as `{Project}.Tests` siblings. No `src/` or root `tests/` tree.
- Core engine code never calls `Console`, never draws UI, and never reads keys. Report all state changes through strongly typed events or front-end contracts. New events are sealed immutable records, one per file, and carry plain serializable data rather than display captions or live service objects.
- Do not widen `InternalsVisibleTo` simply to expose internals to a front end. Make the member `public` when a second front end could need it; otherwise keep it encapsulated.
- The persistence layer must not reference the core business engine or presentation layer. SQLite table and column names are PascalCase; represent persisted data with typed columns and related tables, avoiding unstructured serialized JSON blobs. Keep indexes aligned with common queries, and verify schema behavior and locking against an actual SQLite database (close the database creation descriptor before SQLite opens the file in the same process to preserve POSIX locks).
- Keep temporary/remote file reference caches separate from core session data. Cache handles are opaque and bounded. Credentials, signed URLs, and resumable upload URLs must not enter the cache. Verify lease ownership and conditional invalidation against an actual database.
- Prepare attachments and media from authorized, bounded content, snapshot mutable sources, and use the same bytes for validation, digesting, upload, and replay. Check size limits before snapshotting large files, and validate plain text files as a stream without loading the full file into memory. Keep preparation failures separate from ordinary business errors, and treat caller cancellation as cancellation even when preparation also fails.
- Restrict third-party file upload APIs to their official service endpoints, disable redirects, bound response metadata size, keep unrelated authentication header overrides off upload URLs, and give each phase (starting, sending, processing) its own deadline. Track temporary remote files and ensure they are deleted on success, failure, or cancellation without masking the real result or error.
- Front ends prepare sessions through a unified launch/composition entry point and do not duplicate override, trust, or resume logic.
- Structured options and interactive commands use the shared command path, ensuring direct and queued input share the same validation and busy rules. A next-turn setting is validated when submitted and updates active state and disk only when applied.

## C# conventions

- PascalCase for types and public members, camelCase for locals and parameters, `_camelCase` for private fields.
- Prefix interfaces with `I`.
- Use C# keywords (`string`, `int`) instead of CLR type names.
- Braces on every control-flow block.
- Every `switch` has an explicit fallback.
- Immutable records for value data. Classes for stateful behavior.
- Collection expressions when they improve clarity.
- `nameof` for parameter and code-element references.
- Avoid magic numbers, double negatives, nested loops, and clever compression.
- Nullable reference types stay enabled.
- Declare variables near first use, one variable per declaration.
- Group long constructor parameter lists by responsibility. Use named arguments in mapping code, especially for adjacent values of the same type.

## Async

- External or I/O operations are asynchronous.
- Async methods end in `Async`.
- `CancellationToken` is the last parameter and is propagated.
- Streams return `IAsyncEnumerable<T>`.
- Never call `Result`, `Wait`, or `GetAwaiter().GetResult()`.
- Library-style code uses `ConfigureAwait(false)`.
- Executable host and application-layer code do not need `ConfigureAwait`. Front ends await core calls and never block on them.
- Do not create unobserved background work.

## Safety

- Accessing paths outside the workspace follows least privilege and requires explicit approval or session-level authorization. Classify every path in a batch operation before I/O and apply the strictest rule.
- Path checks follow symbolic links to their canonical final target; a link that leaves the workspace is outside the workspace. Persist the lexical absolute entry path only when it differs from the canonical target for revocation tracking; never use that alias for authorization or re-resolve it.
- Explicit sensitive/credential paths (such as `.ssh`, `.gnupg`, or credential files) stay prohibited or skipped during classification, execution, and workspace-wide search.
- Treat privilege escalation, destructive filesystem commands, pipe-to-shell downloads, force-push, and writes to credential paths as high-risk or forbidden.
- Credential files and configuration files that may contain key references are written with owner-only permissions where the OS allows it.
- Do not put attachment bytes, data URIs, or remote image URIs in composer text, logs, diagnostics, or exception messages. Use stable numbered marker placeholders and keep reference metadata separate from editable text.
- Validate local attachment content by signature, enforce size limits, and preserve exact bytes and MIME type. Do not decode, transform, fetch, or execute media implicitly. Write the media file before its reference so missing or damaged media does not make the rest of the session unreadable.
- Resource budgets and call limits share one ledger atomically across parent and child tasks; retries do not acquire another logical call reservation. Context estimates must not be persisted as actual billing/token usage.
- Provide explicit timeout defaults for command execution and background tasks (allowing `null` or an explicit keyword to remove the limit). Background tasks must remain observable (through status or bounded logs), and shutdown stops their process trees.
- Keep runtime data directories separate from the install tree, and treat them as non-secret storage: do not persist credentials there.

## Dependencies

- Enforce strict dependency boundaries per project: the core engine does not reference UI/terminal rendering or web framework packages; pure protocol/bridge layers prefer shared frameworks (such as `System.Text.Json`) and avoid unnecessary third-party SDKs.
- Test framework and SDK packages (such as `xUnit` and `Microsoft.NET.Test.Sdk`) stay at the same versions across every test project.
- Do not introduce new packages or upgrade existing dependencies without explicit authorization.

## Verification

Build and test using the project's target framework and .NET SDK:

```bash
dotnet build <SolutionName>.sln
dotnet test <SolutionName>.sln
```

- **Cross-platform portability**: When tests run on Windows, macOS, and Linux, tests that touch the real filesystem must not hardcode single-platform paths (such as `/tmp` or a Windows drive root); derive them from `Path.GetTempPath()`, `Path.Combine`, or an existing temporary-directory helper. Tests that only compare path strings and never read or write disk are not constrained.
- **Limit concurrency contention**: On resource-constrained CI runners, run one test project at a time and cap concurrent test collections to reduce contention that can cause network/IPC fixtures to hit deadlines:

```bash
dotnet test <SolutionName>.sln --configuration Release --no-restore -maxcpucount:1 -- xUnit.MaxParallelThreads=2
```

- **Report coverage accurately**: Do not claim coverage a test project does not actually exercise. Asynchronous cancellation, boundary rejections, security policies (such as path traversal, secret-leak checks, and dependency-direction guards), and cross-module integration should be protected by automated or architectural tests.
- **Dependency-direction guards**: Do not weaken existing assembly dependency or architecture constraint tests to make a change pass.
