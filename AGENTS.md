# fbt_unity

Unity port of the Dota 2 custom game fate_balance_tendency (Fate heroes, many ported from a WC3 map).
Hero duels on skills, no creeps: closer to a fighting game than a MOBA. Friends-only host mode.

- Unity 6000.3.28f1 LTS, URP. Machine-specific paths live in `AGENTS.local.md` (gitignored).
- FishNet 4.7.3 (git tag), host mode. Server-authoritative simulation at 60 Hz.
- Never inline `@[docs/STATUS.md]` here: Antigravity truncates any rule file past 24 KB after expanding includes.

## The user

- Writes in Russian: answer in Russian, short; link files instead of retelling them.
- Make design decisions yourself and record non-obvious architectural ones in `docs/DECISIONS.md`. Ask only when genuinely unsure or hard to undo.
- Before porting an ability's effects from Dota (.vpcf import, new particle classes), ask whether to port them or whether the user will make the particles in Unity themselves.
- Visual, feel, HUD, and presentation checks are the user's; write tests only for critical logic. Give a short checklist for eyes.
- A port is finished before the user looks, not after. Read the whole reference (every field the source parses, every branch, the shader it feeds), then diff it against the port field by field and against real data files. Every field is either ported or a `shortcut:` named in the report.
- **Interrupt & clash audit on every skill/counter/grab/dash change**: before finishing any new or modified ability, counter, grab, hold, or custom dash, audit it against the interrupt-safety checklist in `.agents/rules/core.md` (regular skills must never cancel combos, stun-immune skills, Reaction Charm, higher-LVL dashes/shields, or falsely combo-anchor themselves).
- Delegate independent multi-module C# edits to writing subagents (`self`) with disjoint file scopes (explicitly naming the `.agents/rules` file and `docs/ARCHITECTURE.md` section each must read), keeping Unity MCP / scene operations centralized in the coordinator.
- Commit only when the user asks.
- Ports adapt numbers and conventions to this project; never copy Dota or WC3 values blindly. No reference videos: analysis comes from source code and data.
- Hybrid of two sources: WC3 map is the original; Dota addon is the user's copy bent by Dota's limits.
  - Mechanics (what a skill does, LVL, defenses, dashes) come from the Dota addon.
  - Staging comes from WC3: cast times, timings, pauses, animations and their rates, pose durations, facing during casts, camera shake (`docs/WC3_IKKI.md` for Ikki), etc.
  - Engine workarounds in Dota (Stop() keeping a turn, override timers cutting poses, CustomModel tricks) are not mechanics: look at what WC3 does instead.
  - Compare every ported skill with WC3, take the better one, and record non-obvious design choices in `docs/DECISIONS.md`.

## Architecture & knowledge map (one place per fact)

- Layers, enforced by asmdef references pointing down: `Fbt.Core` (pure C#, no UnityEngine) → `Fbt.Vfx` (pure C# particle/MDX runtime) & `Fbt.Net` (FishNet glue) → `Fbt.View` (Unity presentation); `Fbt.Tools` holds editor importers; `Fbt.Core.Tests` and `Fbt.View.Tests` hold EditMode tests. Numbers live in data, behavior in C#.
- At task start: read `docs/STATUS.md` and run `git status --short -- Assets/Fbt docs .agents | Select-Object -First 40` (unfiltered `git status` dumps 1000+ dirty `.meta` lines).
- Before planning or editing any layer: explicitly read its `.agents/rules/*.md` file
  (`.agents/rules/core.md`, `.agents/rules/view.md`, `.agents/rules/net.md`, `.agents/rules/vfx.md`,
  `.agents/rules/map.md`, `.agents/rules/tests.md` — all layer rules use `trigger: manual` so reading
  them once never mutates the system prefix or invalidates prompt cache) and the matching section of
  `docs/ARCHITECTURE.md`; search `docs/API_INDEX.md` with `rg` by class/layer before opening big files
  (never read it end-to-end).
- Detailed references (search by section/keyword rather than reading end-to-end): VFX internals in
  `docs/VFX_RUNTIME.md`, architectural rationale in `docs/DECISIONS.md`, plan in `docs/ROADMAP.md`,
  per-ability specs in `docs/ABILITIES.md`. Never rely on agent memory.
- `DocsFreshnessTests` verifies backticked identifiers/paths in live docs (`docs/archive/` is
  excluded), `docs/API_INDEX.md` freshness, byte budgets on rules/`STATUS.md`/`ARCHITECTURE.md`,
  the emergency `.cs` line brake (`2400`), and hero isolation in shared `Fbt.Core` and shared View/HUD.

## Anti-duplication & extension rules

- **Search facades before writing helpers**: check `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`, `StandControllerAbility`, `ChargePool`, `Modifier`, `MapNavGrid`, `WorldScale`, `ViewRuntimeUtils`, `HudAssets`, `HudFormat`, `HudChrome`, `UnitViews`, `PredictedEventFilter`, `FuyukiDistrictUtils`, `FuyukiMeshGen`) first. Never wrap or copy an existing helper.
- **Rule of Two & dead-plumbing cleanup**: if a new ability, panel, VFX rig, or map builder would repeat ≥30 lines of logic from an existing one, extract the shared base/helper FIRST (and register any new shared facade in `ApiIndexGenerator.cs`) before writing the second copy. When removing or reworking a mechanic, delete ALL of its dead plumbing (zero-impl `AbilityRoles.cs` interfaces, unused flags, dead View branches) — never leave dormant hooks behind.
- **Coordinator-first subagents**: if parallel `self` subagents need a new shared hook or helper, add it in the coordinator first, then delegate disjoint hero files. If a subagent discovers a missing shared helper mid-task, it must flag it to the coordinator instead of copy-pasting a local duplicate into its own file.
- **Polymorphism & role interfaces over hero checks**: shared files in `Assets/Fbt/Core` (outside
  registries `Loadouts`, `TalentCatalog`, `ItemCatalog`, and `ModifierTypes`) and shared View/HUD
  (`HeroPanel`, `GameHud`, `UnitBars`, `FollowCamera`, `PlayerInput`) must never add references to
  concrete hero types (from `Loadouts.PlayableHeroes`) or cross-check another hero's skill.
  Put general contracts on `Ability`, `Modifier`, `AbilityVisual`, or `UnitViews.IUnitLoadoutView`
  (named by game mechanic, never after one skill), and put narrow `I*` role interfaces for rare
  1–2-hero mechanics in `AbilityRoles.cs` so `Ability.cs` never bloats with one-off flags.
- **Single event pipeline (`SimEvent`)**: never add new serialized `*Seq` or `Last*Tick` counters on abilities for one-shot View cues, and never guess hits in View from `Unit.LastDamagedTick` + distance. Emit `SimEvent` via `Simulation.EmitEvent` (`SimEventKind` + `PredictedEventFilter`).
- **Cohesive classes over line-count hacks**: split files by responsibility into dedicated classes —
  never cram multiple statements onto one line or carve artificial `partial` fragments to dodge a
  cap (`DocsFreshnessTests` enforces the `2400`-line brake, `UnitViews` partial-file ratchet, and zero-impl `AbilityRoles.cs` check), and never dump hero/shared
  code into another hero's file. Put **new** hero views in standalone non-`partial` classes under
  `Assets/Fbt/View/Heroes/<Hero>/` implementing `UnitViews.IUnitLoadoutView` (taking `UnitViews` by
  reference rather than adding another `partial class UnitViews`), and shared helpers in neutral facades.

## Working rules

- Use PowerShell, never the Bash tool (Git Bash is slow and stalls here). Smallest change that solves the task.
- **Context discipline (token budget)**:
  - Check `docs/API_INDEX.md` (via `rg -n "^### <Class>" docs/API_INDEX.md`) for shared signatures before opening large Core/Net/View files.
  - **Compact search**: use `rg -n -m 30 <pattern> <dir>` (ripgrep is on PATH) instead of PowerShell `Select-String`; if using `Select-String`, cap and format via `| Select-Object -First 40 | ForEach-Object { "$($_.Filename):$($_.LineNumber): $($_.Line.Trim())" }` — **never** `Format-Table -AutoSize -Wrap`.
  - **Batch tool calls**: avoid 1-tool turns (every turn re-sends full context); issue independent searches, reads, and edits in parallel.
  - For files >300 lines, locate symbols with `rg -n` first and read only targeted `read_file` line ranges — never bulk-read 800-line files end-to-end just for exploration. For huge WC3/Dota files (`war3map.j`), slice exact functions via `rg`/Python or extract a reusable hero note (like `docs/WC3_IKKI.md`) instead of paging repeatedly.
  - **Subagent models**: delegate broad cross-layer discovery (6+ files) to a `research` subagent with `Model="flash"` asking for a compact summary (paths, line ranges, signatures); reserve `inherit` for complex `self` coding subagents.
  - **Session length & screenshots**: keep sessions focused — suggest `/compact` or a fresh chat around 40–60 turns (~150k context) instead of carrying 300k–512k context across phases. Pack rendered views into 1 compact contact-sheet PNG (≤1024 px wide) rather than reading 6–10 separate PNGs, and isolate heavy visual passes in a short session/subagent.
- **Minimal, invariant-only EditMode tests**: write new tests ONLY for critical logic prone to silent regressions (netcode/snapshot sync, prediction/reconciliation, core combat/clash/tick-order invariants, `MapNavGrid`/FoW geometry, and complex multi-step Core state machines). **Never** write balance/KV-number mirror tests, per-skill `.vpcf` asset audits, View/HUD/model/animation presentation tests, or sprawl files (`*BalanceTests`, `*ReworkTests`, `*TalentTests`, `*PresentationTests`, `*AuditFixTests`). Keep at most **one** `<Hero>Tests.cs` per hero (and `HeroSnapshotSyncTests` for roster-wide snapshot parity); keep `Fbt.View.Tests` to `DocsFreshnessTests` + `LayerAuditFixTests` only.
- **Doc sync scaled by task size**:
  - *Small fix or balance tweak*: update `PatchNotesPanel.cs` + Codex/tooltips (if gameplay/balance
    changed), update `docs/STATUS.md` (≤ 6500 B, 2–5 items in "Last session"), and run affected
    tests + `DocsFreshnessTests`. Skip `DECISIONS.md` / `ARCHITECTURE.md` / `API_INDEX.md` unless
    architecture or public facades changed.
  - *Feature or architectural change*: also record **only** non-obvious architectural/design
    trade-offs ("why X over Y") in the matching topic section of `docs/DECISIONS.md` (never log
    balance tweaks or bugfixes there — those live in git and `PatchNotesPanel.cs`), update
    `docs/ARCHITECTURE.md` (compact system map, ≤ 36 KB, no file/field inventories) /
    `docs/VFX_RUNTIME.md` / `docs/ABILITIES.md` / `.agents/rules` if affected, and regenerate
    `docs/API_INDEX.md` if public facades changed.
- **Patch Notes & Codex**: for any balance or gameplay-mechanics change (heroes, talents, masters,
  items, rounds/economy), check `PatchNotesPanel.LatestPatchReleased` in `PatchNotesPanel.cs`:
  - if `true`, first archive `PatchNotesPanel.BuildLatestVersion` into `PatchNotesPanel.Archive.cs`,
    open `+0.0.1` (today's date) in `PatchNotesPanel.BuildLatestVersion`, and reset
    `LatestPatchReleased = false`;
  - if `false`, append/update `PatchNotesPanel.BuildLatestVersion` (`PatchNotesPanel.Versions` `[0]`,
    driving Codex `"НОВОЕ"` badges) in place without bumping the version unless asked.
  Always keep Codex/tooltip descriptions in sync (`AbilityVisual`, `TalentVisual`, `ItemVisual`,
  `CodexCatalog`). (`Tools/Launcher/publish-release.ps1` sets `LatestPatchReleased = true` on release.)
- Collaboration: feature branches (`feat/...`, `fix/...`), merge into `main` via PR/rebase; avoid parallel edits to `Assets/Scenes/Fuyuki.unity` (`Assets/Scenes/SampleScene.unity` is fallback); do not commit noisy `ProjectSettings/` diffs.

## Unity editor: commands and traps

- Targeted tests (stop Play Mode first):
  - During edits: batch script edits, run `refresh_unity`, check `read_console`, and run only directly affected fixtures (`run_tests` + `get_test_job`). Skip test runs on pure View/VFX/HUD edits.
  - Before finishing / `/handoff`: run affected critical fixtures + `DocsFreshnessTests` (run full `Fbt.Core.Tests` when shared `Fbt.Core`/netcode plumbing changed; `Fbt/Docs/Regenerate API Index` if facades changed).
- `unityMCP` exact args (call directly without re-reading schema JSONs; never poll `mcpforunity://editor/state` in a loop — `wait_for_ready: true` waits for readiness):
  - `refresh_unity`: `{"compile":"request","mode":"if_dirty","scope":"scripts","wait_for_ready":true}`
  - `read_console`: `{"action":"get","types":["error"],"count":"20","format":"plain","include_stacktrace":false}`
  - `run_tests`: `{"mode":"EditMode","group_names":["..."],"include_failed_tests":true}` → `get_test_job`: `{"job_id":"...","wait_timeout":30,"include_failed_tests":true}`
  - `execute_code`: `{"action":"execute","code":"..."}` (keep scripts short & verified; move repeated render/audit harnesses into `Assets/Fbt/Tools/Editor/` instead of retrying large inline C# blocks).
- Never call `execute_code` (especially `Camera.Render`), `refresh_unity`, and `run_tests` in parallel in the same turn — concurrent shader compile + test runner crashes the editor natively.
- Recompiling during Play Mode breaks FishNet sockets (`ObjectDisposedException`). Warn the user before `refresh_unity` if they are in Play Mode, then stop Play Mode.
- MCP `manage_camera` screenshot with `camera` and `view_position` moves that camera permanently; omit `camera` or restore it.
- Failed compiles leave old assemblies testable: read compile errors and check the new test count.
- Play Mode pauses unfocused: set `EditorApplication.isPaused` + `EditorApplication.Step` in `execute_code`, then render a `Camera` to RT. Never start FishNet host from `execute_code` while paused (floods SendAsServer NREs and crashes next Play entry). Effects alone: `VfxPlayer.Play` with control points, no network.
- After a Play Mode domain reload or FishNet disposed-socket errors, restart the editor before entering Play again.
- Batchmode tests (editor closed; paths from `AGENTS.local.md`): `& '<Unity.exe>' -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Multi-line commit messages: use `git commit -F` with a scratchpad file; piped here-strings fail.
- Second player: Window → Multiplayer → Multiplayer Play Mode, enable Player 2, Play, Host in main, Join in Player 2. Latency: Network → `TransportManager` → Latency Simulator (resets on Stop).

## Source project

- Paths per machine live in `AGENTS.local.md` (Dota addon: Lua in game/scripts/vscripts, KV in game/scripts/npc, particles in content/particles, specs in CUSTOM_API.md & `docs/ABILITIES.md`; WC3 sources/CASC; ValveResourceFormat). `VfxImporter` reads `$env:FBT_DOTA_ADDON`, `$env:FBT_SOURCE2VIEWER_CLI`, `$env:FBT_DOTA_DIR`; `Wc3MdxImporter` reads `$env:FBT_WC3_MAP`, `$env:FBT_WC3_CASC`, `$env:FBT_BLP_CLI`.
