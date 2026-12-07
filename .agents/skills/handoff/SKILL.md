---
name: handoff
description: End-of-session knowledge handoff for fbt_unity. Refreshes docs/STATUS.md, DECISIONS, ARCHITECTURE, path rules and checks docs against code, so the next agent session starts with the full picture. Use at the end of a session, after a finished task, or when the user says "handoff", "wrap up", "save context", "закончили".
---

# Handoff

The next agent knows only what is in the repo. Leave it the current truth, briefly.
Work through the steps in order; skip a step only when nothing changed for it.

1. **Facts from git.** Run `git status --short` and `git log --oneline -5`. Note what is
   uncommitted. Do not commit unless the user asked.

2. **`docs/STATUS.md` — rewrite in full** (≤ 6500 bytes / ≤ 65 lines, enforced by `DocsFreshnessTests`;
   never `@`-inlined in `AGENTS.md`; use normal readable line wrapping instead of 800-char single-line walls):
   - Where we are: roadmap state, what works, what the user has and has not verified.
   - Last session: 2–5 concise bullets of what changed and what was tried and rejected (history lives in git).
   - Not committed: one line, from step 1.
   - Open threads, in order: concrete next actions, each one line.
   - Update the date in the header. Drop anything already done or no longer true.

3. **`docs/DECISIONS.md`** (search-indexed reference; keep its top Table of Contents accurate) — one entry per
   non-obvious decision made this session, in its topic section. A decision that replaces an older one: edit
   the old entry in place and keep the old choice in its rejected list with the reason. Never leave two
   contradicting entries.

4. **`docs/ARCHITECTURE.md` & API/VFX docs** — keep `docs/ARCHITECTURE.md` as a compact map
   (≤ 26 KB, readable wrapped bullets) for systems changed this session, put VFX internals in `docs/VFX_RUNTIME.md`,
   and regenerate `docs/API_INDEX.md` via `Fbt/Docs/Regenerate API Index` (`ApiIndexGenerator.Regenerate`)
   if public facades changed. No history, no step numbers; name types/constants instead of numbers.

5. **`.agents/rules`** — every trap hit this session (a tool quirk, a broken version, an
   ordering rule, an easy mistake) goes into the rule file of the layer it belongs to (keeping
   its `trigger: glob` frontmatter intact). Editor and tool traps not tied to a layer go into
   `AGENTS.md` "Unity editor: commands and traps". Keep each rule file ≤ 8000 bytes / ≤ 60 lines
   (enforced by `DocsFreshnessTests`); merge or delete stale lines, and never duplicate global `AGENTS.md` rules.

6. **User preferences** learned this session (how they want to work, what they check
   themselves) go into `AGENTS.md` "The user". Keep `AGENTS.md` ≤ 16000 bytes / ≤ 120 lines
   (enforced by `DocsFreshnessTests`).

7. **`docs/ROADMAP.md` & Patch Notes/Codex** — mark finished steps with the date (or reorder if the plan changed).
   If balance or gameplay mechanics changed this session, verify `PatchNotesPanel.cs` (top entry `PatchNotesPanel.Versions` `[0]`,
   without bumping the version number unless preparing a release) and Codex/tooltip texts (`AbilityVisual`, `TalentVisual`,
   `ItemVisual`, `CodexCatalog`) are up to date.

8. **Verify.** Run `DocsFreshnessTests` (in `Fbt.View.Tests`) plus any critical fixtures affected
   by this session through the Unity MCP (stop Play Mode first; run full `Fbt.Core.Tests` only if
   shared `Fbt.Core`/netcode/snapshot plumbing changed). `DocsFreshnessTests` must pass:
   it fails when a doc names a missing type/member/filename/path or when `docs/API_INDEX.md` is
   stale (`DocsFreshnessTests.ApiIndex_IsUpToDate`). Fix the doc or regenerate the index, not the test.

9. **Report** to the user in two or three lines: what was updated, what is uncommitted.
