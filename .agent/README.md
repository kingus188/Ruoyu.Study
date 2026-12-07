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

## Gitee API token

Pull request and merge automation on Gitee uses the API v5 token stored outside the repository at `~/.gitee/token` (plain text, token only). Read it with `TOKEN=$(cat ~/.gitee/token)` and pass it as the `access_token` parameter; never print, commit or copy its value into the repository. The git credential helper stores the website password, not an API token — do not rely on `git credential fill` for API calls.

General design, debugging, testing, review and verification workflows come from user instructions and the Skills available in the current environment; no duplicate prompts are maintained in this directory.
