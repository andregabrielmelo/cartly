---
title: "ADR 035: Tests run on Microsoft.Testing.Platform"
weight: 350
---

# ADR 035: Tests run on Microsoft.Testing.Platform

## Status
Accepted. Recorded after the fact; decided on 2026-12-06. Amends [ADR 006]({{< relref "architecture-decisions/adr-006-testing-strategy" >}}), whose test projects and conventions stand.

## Context
xUnit v3 runs on Microsoft.Testing.Platform, and Microsoft.Testing.Platform 2.x no longer runs under VSTest on the .NET 10+ SDK, so `dotnet test` refused to start. The SDK's `dotnet test` can run Microsoft.Testing.Platform directly instead, once the repository opts in.

Alternatives considered:
- **Pin Microsoft.Testing.Platform 1.x** to keep VSTest. A dead end: every test package moves forward.
- **Run each test project as an executable.** Works, but loses `dotnet test` over the solution, which CI and `BuildTestFormat.cs` use.

## Decision
**`global.json` sets `"test": { "runner": "Microsoft.Testing.Platform" }`,** at the repository root, so every `dotnet test` in the repository runs on it, locally and in CI.

## Consequences
- `dotnet test Cartly.slnx` runs every test project again, with Microsoft.Testing.Platform's own options: `--output Detailed` lists every test (VSTest's `--logger`), and `--filter` still takes the VSTest syntax.
- **Test projects run in parallel by default,** and a container one of them starts adds a network interface, which makes Chromium abandon the browser test's request in flight (`net::ERR_NETWORK_CHANGED`). A solution-wide run passes `--max-parallel-test-modules 1`, as CI does; `BuildTestFormat.cs` already runs one project at a time.
- **A test project that runs no tests fails with exit code 8.** A filter that empties one, such as `--filter "Category!=RequiresDocker"` for the Aspire tests, needs `--ignore-exit-code 8`; `BuildTestFormat.cs --no-docker` passes it.
- Guides and scripts written for VSTest (`--logger trx`, `-- RunConfiguration`) don't apply; the [Testing]({{< relref "stack/testing" >}}) page has the current commands.
