---
title: "The ADR process"
weight: 1
aliases:
  - "/architecture-decisions/readme/"
---

# Architecture Decision Records (ADR)

## What is an ADR?

An Architecture Decision Record documents a significant architecture decision: the context that led to it, the decision itself, and its consequences. It's a historical record, not a living design doc.

## Why bother

- **Knowledge management** - the reasoning behind a decision outlives the person who made it.
- **Onboarding** - new contributors can see *why* something is the way it is, not just that it is.
- **Avoiding re-litigation** - "why don't we just use X" gets answered by a link instead of a meeting.

## Writing one

1. One ADR per decision. Don't conflate several decisions into one record.
2. Explain the context - what problem or constraint prompted the decision, and what alternatives were considered.
3. State the decision plainly, then its consequences (including the downsides - every decision has trade-offs).
4. ADRs are immutable once accepted. If a decision changes, write a new ADR that supersedes or amends the old one, and link back to it - don't edit history.
5. File naming: `adr-NNN-short-kebab-case-title.md`, numbered sequentially, with `weight` ten times the number.
6. Add a row to the table in [Architecture Decisions]({{< relref "architecture-decisions" >}}).

## When a decision changes

Never add an "Update" paragraph to an accepted ADR. Instead:
1. **Write a new ADR** with the new decision, its context (what changed and why) and its consequences. Its Status names what it changes: `Supersedes [ADR N]`, `Supersedes in part [ADR N] (what)` or `Amends [ADR N] (what)`.
2. **Change only the old ADR's Status line,** to link forward: `Superseded by [ADR M]`, `Superseded in part by [ADR M] (what)` or `Amended by [ADR M] (what)`. Its body stays as it was.
3. **Update the index table** and the pages that describe the current design (the guides, the stack pages, `AGENTS.md`), which follow the newest decision.

A decision made without an ADR and found later is recorded the same way, as a new ADR that says "Recorded after the fact" and when it was decided.

The Status values are `Proposed`, `Accepted`, `Accepted` with `Amended by` or `Superseded in part by`, and `Superseded by`.

## Template

```markdown
---
title: "ADR NNN: Short title"
weight: NNN
---

# ADR NNN: Short title

## Status
Proposed | Accepted | Superseded by [ADR XXX](...)

## Context
What problem or constraint led to this decision? What alternatives were considered?

## Decision
What was decided.

## Consequences
What becomes easier or harder as a result. Include the trade-offs, not just the upside.
```

## Further reading

- [Documenting Architecture Decisions (Michael Nygard)](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions)
- [Markdown Architectural Decision Records (MADR)](https://adr.github.io/madr/)
- [adr.github.io](https://adr.github.io/)
