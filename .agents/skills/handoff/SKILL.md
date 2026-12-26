---
name: handoff
description: End-of-session knowledge handoff for fbt_unity. Refreshes docs/STATUS.md, DECISIONS, ARCHITECTURE, path rules and checks docs against code, so the next agent session starts with the full picture. Use at the end of a session, after a finished task, or when the user says "handoff", "wrap up", "save context", "закончили".
---

# Handoff

The next agent knows only what is in the repo. Leave it the current truth, briefly.
Work through the steps in order; skip a step only when nothing changed for it.

1. **Facts from git.** Run `git status --short -- Assets/Fbt docs .agents | Select-Object -First 40`
   (unfiltered `git status` dumps 1000+ dirty `.meta` lines) and `git log --oneline -5`. Note what
   is uncommitted. Do not commit unless the user asked.

2. **`docs/STATUS.md` — rewrite in full** (≤ 6500 bytes, enforced by `DocsFreshnessTests`;
   never `@`-inlined in `AGENTS.md`; use normal readable line wrapping):
   - Where we are: roadmap state, what works, what the user has and has not verified.
   - Last session: 2–5 concise bullets of what changed and what was tried and rejected (history lives in git).
   - Not committed: one line, from step 1.
   - Open threads, in order: concrete next actions, each one line.
   - Update the date in the header. Drop anything already done or no longer true.

3. **`docs/DECISIONS.md`** (≤ 120 KB, enforced by `DocsFreshnessTests`; **systemic** architectural
   & design decisions **only**; keep its top Table of Contents accurate) — add one concise entry per
   non-obvious systemic trade-off ("why X over Y") in its matching topic section. Do **not** log
   per-hero/per-skill implementation summaries, balance tweaks, or bugfixes here (those live in git
   and `PatchNotesPanel.cs`), and never append non-map entries to the bottom `## Map & navigation`
   section. When replacing an older decision, edit it in place and keep the old choice in its
   rejected list; archive obsolete logs under `docs/archive/` if approaching the byte cap.

4. **`docs/ARCHITECTURE.md` & API/VFX docs** — keep `docs/ARCHITECTURE.md` as a high-level
   subsystem map (≤ 36 KB, no exhaustive lists of partials or fields) for systems changed this
   session, put VFX internals in `docs/VFX_RUNTIME.md`, register any new shared facade class in
   `ApiIndexGenerator.cs`, and regenerate `docs/API_INDEX.md` via
   `Fbt/Docs/Regenerate API Index` (`ApiIndexGenerator.Regenerate`) if public/indexed facades changed.
   No history, no step numbers; name types/constants instead of numbers.

4b. **Duplication, dead-code & GPU-leak hygiene check** — review the session's `git diff`:
   - Did we copy ≥30 lines from another hero/panel/builder instead of extracting a shared helper?
   - If a mechanic was removed/reworked, were all dead `AbilityRoles.cs` interfaces, flags, and View branches deleted?
   - Does every new static `Mesh`/`Material`/`Texture2D` (`HideFlags.DontSave`/`HideFlags.HideAndDontSave`) have static disposal (like `ViewRuntimeUtils.DisposeSharedAssets`) + `beforeAssemblyReload` + `UnitViews.OnDestroy` wiring?

5. **`.agents/rules`** — every trap hit this session (a tool quirk, a broken version, an
   ordering rule, an easy mistake) goes into the rule file of the layer it belongs to (keeping
   its `trigger: model_decision` + `description:` frontmatter intact). Editor and tool traps not tied
   to a layer go into `AGENTS.md` "Unity editor: commands and traps". Keep each rule file ≤ 8000 bytes
   (enforced by `DocsFreshnessTests`); merge or delete stale lines, and never duplicate `AGENTS.md` rules.

6. **User preferences** learned this session (how they want to work, what they check
   themselves) go into `AGENTS.md` "The user". Keep `AGENTS.md` ≤ 16000 bytes (enforced by
   `DocsFreshnessTests`).

7. **`docs/ROADMAP.md` & Patch Notes/Codex** — mark finished steps with the date (or reorder if the plan changed).
   If balance or gameplay mechanics changed this session, follow `.agents/skills/codex-and-patchnotes/SKILL.md`
   to update `PatchNotesPanel.cs` and verify Codex/tooltip copy (`AbilityVisual`, `TalentVisual`,
   `ItemVisual`, `CodexCatalog`) is up to date.

8. **Verify.** Run `DocsFreshnessTests` (in `Fbt.View.Tests`) plus any critical fixtures affected
   by this session through the Unity MCP (stop Play Mode first; run full `Fbt.Core.Tests` only if
   shared `Fbt.Core`/netcode/snapshot plumbing changed). `DocsFreshnessTests` must pass:
   it fails when a doc names a missing type/member/filename/path or when `docs/API_INDEX.md` is
   stale (`DocsFreshnessTests.ApiIndex_IsUpToDate`). Fix the doc or regenerate the index, not the test.

9. **Report** to the user in two or three lines: what was updated, what is uncommitted.
