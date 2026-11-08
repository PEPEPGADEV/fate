# fbt_unity

Unity port of the Dota 2 custom game `H:\mcp\fate_balance_tendency` (Fate heroes,
many ported from a WC3 map). Played with friends only: one player hosts, others join.

- Unity 6000.3.28f1 LTS, URP. Editor: `H:\Unity\6000.3.28f1\Editor\Unity.exe`.
- Networking: FishNet, host mode (no dedicated server).

## Architecture

Read `docs/ARCHITECTURE.md` before changing systems. Short version:

- `Core` — pure C# simulation, no `UnityEngine`. Fixed tick, deterministic.
  Units, abilities, modifiers, timers, damage, rounds.
- `Net` — FishNet adapter. Server authoritative; client predicts own movement/dashes.
- `View` — Unity presentation: models, animation, VFX runtime, UI Toolkit.
- `Tools` — importers/converters (Dota KV, `.vpcf`, WC3 MDX).
- Layer boundaries are enforced with asmdef references. Never add a reference
  that points upward (Core must not see Net/View/UnityEngine).
- Hero and ability numbers live in data (JSON), behavior lives in C#.

## Where knowledge lives

- `docs/ARCHITECTURE.md` — layers, system contracts, public APIs.
- `docs/DECISIONS.md` — why things are the way they are. Append a short entry
  for every non-obvious decision. Read before re-opening a settled question.
- `docs/ABILITIES.md` — per-hero/ability behavior (create with the first hero).
- `docs/ROADMAP.md` — stages, current step, measured size of the source project.
- Facts about code go in these docs, not in agent memory.

## Working rules

- Use PowerShell, never the Bash tool (Git Bash is slow and stalls here).
- Keep chat replies short; link files instead of retelling them.
- Smallest change that solves the task; match existing style.
- Every new Core mechanic gets an EditMode test.
- Visual and feel checks are the user's; logic is verified by tests.
- Commit only when the user asks.
- Ports adapt numbers and conventions to this project's scale; never copy
  WC3 or Dota values blindly. The user will not record reference videos —
  analysis comes from source code and data.

## Commands

- Tests while the editor is open: run them through the Unity MCP (`testing` tool group).
- Tests with the editor closed (batchmode cannot open a project that is already open):
  `& 'H:\Unity\6000.3.28f1\Editor\Unity.exe' -batchmode -projectPath H:\fbt_unity -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Compile errors: Unity MCP console, or `Logs\tests.log` after a batchmode run.

## Source project

- Dota addon: `H:\mcp\fate_balance_tendency` (Lua in `game/scripts/vscripts`,
  KV in `game/scripts/npc`, particles in `content/particles`). Its `CUSTOM_API.md`
  and `docs/ABILITIES.md` are the spec for ported behavior.
- WC3 sources and tools: `H:\jo_fbt`.
