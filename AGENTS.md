# Agent Instructions

These instructions apply to the entire repository.

## Required reading

Read these documents before changing production code:

1. `BUSINESS.md` defines the product boundary and terminology. (This document has not yet been written, so the file does not exist.)
2. `ARCHITECTURE.md` defines component ownership and runtime semantics. (This document has not yet been written, so the file does not exist.)
3. `STANDARDS.md` defines coding, dependency, and verification rules.
4. `TODO.md` buckets deferred, priority, and undecided work. It does not change product scope. `BUSINESS.md` remains authoritative. (This document has not yet been written, so the file does not exist.)

## Non-negotiable invariants

- Do not add, remove, or update packages without explicit user approval.
- Runtime text is plain English. No emoji in exceptions, logs, or UI chrome.
- Secrets never appear in source, logs, diagnostics, or commit contents.
- Non-schema updates, notifications, or session identifiers are sent only to clients that have opted in via capability flags.
- Public data values are immutable. One type per file. File-scoped namespaces.
- No top-level statements. Explicit `Program.Main`.

## Change rules

- Ask before adding a project, a public architectural boundary, or a new provider family.
- Do not perform repository history operations (such as rebase, amend, reset, or force-push) unless explicitly requested.
