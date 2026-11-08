---
name: handoff
description: End-of-session knowledge handoff for fbt_unity. Refreshes docs/STATUS.md, DECISIONS, ARCHITECTURE, path rules and checks docs against code, so the next agent session starts with the full picture. Use at the end of a session, after a finished task, or when the user says "handoff", "wrap up", "save context", "закончили".
---

# Handoff

The next agent knows only what is in the repo. Leave it the current truth, briefly.
Work through the steps in order; skip a step only when nothing changed for it.

1. **Facts from git.** Run `git status --short` and `git log --oneline -5`. Note what is
   uncommitted. Do not commit unless the user asked.

2. **docs/STATUS.md — rewrite in full** (≤ 40 lines, keep its sections):
   - Where we are: roadmap step, what works, what the user has and has not verified.
   - Last session: 2–5 bullets of what changed and what was tried and rejected.
   - Not committed: one line, from step 1.
   - Open threads, in order: concrete next actions, each one line.
   - Update the date in the header. Drop anything already done or no longer true.

3. **docs/DECISIONS.md** — one entry per non-obvious decision made this session, in its
   topic section. A decision that replaces an older one: edit the old entry in place and
   keep the old choice in its rejected list with the reason. Never leave two contradicting
   entries.

4. **docs/ARCHITECTURE.md** — for every system changed this session, rewrite its section
   to describe what exists now. No history, no step numbers. Name types and constants
   instead of copying numbers.

5. **.claude/rules/** — every trap hit this session (a tool quirk, a broken version, an
   ordering rule, an easy mistake) goes into the rule file of the layer it belongs to.
   Editor and tool traps that are not tied to a layer go into CLAUDE.md "Unity editor:
   commands and traps". Keep each file ≤ 50 lines; merge or delete stale lines.

6. **User preferences** learned this session (how they want to work, what they check
   themselves) go into CLAUDE.md "The user". Keep CLAUDE.md ≤ 100 lines.

7. **docs/ROADMAP.md** — mark finished steps with the date; add or reorder steps if the
   plan changed.

8. **Verify.** Run the EditMode tests through the Unity MCP (stop Play Mode first).
   `DocsFreshnessTests` must pass: it fails when a doc names a type, member or path that
   no longer exists. Fix the doc, not the test, unless the backticked word is not code.

9. **Report** to the user in two or three lines: what was updated, what is uncommitted.
