# Agent Configuration

`AGENTS.md` is the single authoritative entry point for core cross-Agent rules.

## Shared policies

- `rules/documentation-policy.md`: authoritative documentation locations, synchronization conditions and transition rules.
- `rules/coding-policy.md`: .NET and Vue/TypeScript coding standards.

## Design records

- `designs/`: approved Agent and repository governance designs.
- `plans/`: staged plans awaiting execution; clean them up as planned once executed.

## Runtime adapters

- Trae: `.trae/rules/00-baseline.md` points to `AGENTS.md`.
- Codex: reads `AGENTS.md` directly.

General design, debugging, testing, review and verification workflows come from user instructions and the Skills available in the current environment; no duplicate prompts are maintained in this directory.
