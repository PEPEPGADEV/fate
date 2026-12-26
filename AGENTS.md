# fbt_unity

Unity port of the Dota 2 custom game fate_balance_tendency (Fate heroes, many ported from a WC3 map).
Hero duels on skills, no creeps: closer to a fighting game than a MOBA. Friends-only host mode.

- Unity 6000.3.28f1 LTS, URP. Machine-specific paths live in `AGENTS.local.md` (gitignored).
- FishNet 4.7.3 (git tag), host mode. Server-authoritative simulation at 60 Hz.
- Never inline `@[docs/STATUS.md]` here: Antigravity truncates any rule file past 24 KB after expanding includes.

## The user

- Writes in Russian: answer in Russian, short; link files instead of retelling them.
- Make design decisions yourself and record non-obvious architectural ones in `docs/DECISIONS.md`. Ask only when genuinely unsure or hard to undo.
- **Visual & feel split**: agents verify static renders, poses, shaders, and VFX via offscreen PNGs (`.agents/rules/local-visual.md`); live Play Mode feel, motion, and HUD UX checks are the user's (give a short checklist for eyes).
- **Interrupt & clash audit (mandatory)**: before finishing any new or modified ability, counter, grab, hold, or custom dash, audit it against the interrupt-safety checklist in `.agents/rules/core.md` (regular skills must never cancel combos, stun-immune skills, Reaction Charm, higher-LVL dashes/shields, or falsely combo-anchor themselves).
- **Parallel subagents**: for large independent multi-module C# edits (3+ modules or 6+ files), delegate disjoint file scopes to writing subagents (`self`, explicitly naming the `.agents/rules` file and `docs/ARCHITECTURE.md` section each must read); keep Unity MCP / scene operations centralized in the coordinator.
- **Dota/WC3 ports** (applies when porting or auditing Dota/WC3 sources): mechanics/LVL/defenses come from the Dota addon, staging/timings/animations come from WC3 (ignore Dota engine workarounds); adapt numbers, diff every field (`shortcut:` for omissions) before the user looks, and load `.agents/skills/wc3-port-audit/SKILL.md`.
- Commit only when the user asks.

## Architecture & knowledge map (one place per fact)

- Layers, enforced by asmdef references pointing down: `Fbt.Core` (pure C#, no UnityEngine) → `Fbt.Vfx` (pure C# particle/MDX runtime) & `Fbt.Net` (FishNet glue) → `Fbt.View` (Unity presentation); `Fbt.Tools` holds editor importers; `Fbt.Core.Tests` and `Fbt.View.Tests` hold EditMode tests. Numbers live in data, behavior in C#.
- **Task start** (for coding/repo tasks; skip on pure questions): read `docs/STATUS.md` and run `git status --short -- Assets/Fbt docs .agents | Select-Object -First 40` (unfiltered `git status` dumps 1000+ dirty `.meta` lines).
- **Before planning or editing any layer**: read its conditional `.agents/rules/*.md` file (advertised via `trigger: model_decision` — reading once never mutates the system prefix) and the matching section of `docs/ARCHITECTURE.md`; search `docs/API_INDEX.md` with `rg` by class/layer before opening big files (never read it end-to-end).
- **Detailed references** (search by section/keyword, never end-to-end): VFX internals in `docs/VFX_RUNTIME.md`, architectural rationale in `docs/DECISIONS.md`, plan in `docs/ROADMAP.md` (live ability truth lives in `Assets/Fbt/Core/Heroes`, `.kv.txt`, and `AbilityVisual`; archived legacy port notes in `docs/archive/ABILITIES.md`). Never rely on agent memory.
- `DocsFreshnessTests` verifies backticked identifiers/paths in live docs (`docs/archive/` excluded), `docs/API_INDEX.md` freshness, rule/`STATUS.md`/`ARCHITECTURE.md`/`DECISIONS.md` byte budgets, the `2400`-line `.cs` brake, `AbilityRoles.cs` zero-impl check, `UnitViews` partial ratchet, and hero isolation in shared Core and View/HUD.

## Anti-duplication & extension rules

- **Search facades first**: check `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`, `StandControllerAbility`, `ChargePool`, `Modifier`, `MapNavGrid`, `WorldScale`, `ViewRuntimeUtils`, `HudAssets`, `HudFormat`, `HudChrome`, `UnitViews`, `PredictedEventFilter`, `FuyukiDistrictUtils`, `FuyukiMeshGen`) before writing helpers. Never wrap or copy an existing helper.
- **Rule of Two & dead-plumbing cleanup**: if a new ability, panel, VFX rig, or map builder would repeat ≥30 lines from an existing one, extract the shared base/helper FIRST (and register new shared facades in `ApiIndexGenerator.cs`). When removing/reworking a mechanic, delete ALL dead plumbing (zero-impl `AbilityRoles.cs` interfaces, unused flags, dead View branches).
- **Coordinator-first subagents**: add needed shared hooks/helpers in the coordinator first, then delegate disjoint hero files. Subagents discovering a missing shared helper must flag it instead of duplicating locally.
- **Zero hero refs in shared code**: shared `Fbt.Core` (outside registries `Loadouts`, `TalentCatalog`, `ItemCatalog`, `ModifierTypes`) and shared View/HUD (`HeroPanel`, `GameHud`, `UnitBars`, `FollowCamera`, `PlayerInput`) must never reference concrete hero types (`Loadouts.PlayableHeroes`) or cross-check another hero's skill. Put general contracts on `Ability`, `Modifier`, `AbilityVisual`, or `UnitViews.IUnitLoadoutView` (named by mechanic), and rare 1–2-hero role interfaces (`I*`) in `AbilityRoles.cs`.
- **Single event pipeline (`SimEvent`)**: emit one-shot View cues via `Simulation.EmitEvent` (`SimEventKind` + `PredictedEventFilter`); never add new serialized `*Seq` or `Last*Tick` counters or guess hits in View from `Unit.LastDamagedTick` + distance.
- **Cohesive classes over hacks**: split files by responsibility — never cram multiple statements onto one line or carve artificial `partial` fragments. Put **new** hero views in standalone non-`partial` classes under `Assets/Fbt/View/Heroes/<Hero>/` implementing `UnitViews.IUnitLoadoutView`.

## Working rules

- Shell is Windows PowerShell 5.1 (use `;` and check `$LASTEXITCODE`, never `&&`/`||`). Smallest change that solves the task.
- **Context discipline (token budget)**:
  - Check `docs/API_INDEX.md` (`rg -n "^### <Class>" docs/API_INDEX.md`) before opening large Core/Net/View files.
  - **Compact search**: use `rg -n -m 30 <pattern> <dir>` instead of `Select-String`; if using `Select-String`, cap via `| Select-Object -First 40 | ForEach-Object { "$($_.Filename):$($_.LineNumber): $($_.Line.Trim())" }` — **never** `Format-Table -AutoSize -Wrap`.
  - **Batch tool calls**: avoid 1-tool turns; issue independent searches, reads, and edits in parallel.
  - For files >300 lines, locate symbols with `rg -n` first and read targeted `read_file` line ranges. For huge WC3/Dota files (`war3map.j`), slice exact functions via `rg`/Python or extract a reusable hero note (`docs/WC3_IKKI.md`).
  - **Subagent models**: delegate broad cross-layer discovery (6+ files) to `research` with `Model="flash"` asking for a compact summary (paths, line ranges, signatures); reserve `inherit` for complex `self` coding subagents.
  - **Session length & screenshots**: suggest `/compact` or a fresh chat around 40–60 turns (~150k context). Keep visual contact sheets compact (2×2 close-framed cells, ≤4 per PNG) and isolate heavy visual passes.
- **Minimal, invariant-only EditMode tests**: test ONLY critical logic prone to silent regressions (netcode/snapshot sync, prediction, core combat/clash/tick-order, `MapNavGrid`/FoW geometry, complex Core state machines). **Hard bans**: no KV-number mirror tests, no `.vpcf`/View/HUD/model/animation presentation tests, no sprawl files (`*BalanceTests`, `*ReworkTests`, `*TalentTests`, `*PresentationTests`, `*AuditFixTests`); max one `<Hero>Tests.cs` per hero. Read `.agents/rules/tests.md` before writing tests.
- **Gameplay/balance changes → Patch Notes & Codex (mandatory)**: any change to heroes, talents, masters, items, or rounds/economy must follow `.agents/skills/codex-and-patchnotes/SKILL.md` (`PatchNotesPanel.cs` + Codex/tooltips).
- **Doc sync scaled by task size**:
  - *Small fix or balance tweak*: update Patch Notes + Codex (if gameplay changed) and run affected tests + `DocsFreshnessTests`. Update `docs/STATUS.md` at milestone/session end (`/handoff`). Skip `DECISIONS.md` / `ARCHITECTURE.md` / `API_INDEX.md` unless architecture or public facades changed.
  - *Feature or architectural change*: also record **only** non-obvious systemic architectural trade-offs ("why X over Y" — never per-hero/session changelogs) in the matching topic section of `docs/DECISIONS.md` (≤ 120 KB), update `docs/ARCHITECTURE.md` (≤ 36 KB) / `docs/VFX_RUNTIME.md` / `.agents/rules` if affected, regenerate `docs/API_INDEX.md` if public facades changed, and refresh `docs/STATUS.md` (≤ 6500 B).
- Collaboration: feature branches (`feat/...`, `fix/...`), merge into `main` via PR/rebase; avoid parallel edits to `Assets/Scenes/Fuyuki.unity` (`Assets/Scenes/SampleScene.unity` is fallback); do not commit noisy `ProjectSettings/` diffs.

## Unity editor: commands and traps

- Targeted tests (stop Play Mode first): batch edits → `refresh_unity` → `read_console` → run only affected fixtures (skip on pure View/VFX/HUD edits). Before finishing / `/handoff`: run affected fixtures + `DocsFreshnessTests` (full `Fbt.Core.Tests` when shared `Fbt.Core`/netcode plumbing changed; `Fbt/Docs/Regenerate API Index` if facades changed).
- `unityMCP` exact args (call directly without re-reading schemas; `wait_for_ready: true` replaces polling `mcpforunity://editor/state`):
  - `refresh_unity`: `{"compile":"request","mode":"if_dirty","scope":"scripts","wait_for_ready":true}`
  - `read_console`: `{"action":"get","types":["error"],"count":"20","format":"plain","include_stacktrace":false}`
  - `run_tests`: `{"mode":"EditMode","group_names":["..."],"include_failed_tests":true}` → `get_test_job`: `{"job_id":"...","wait_timeout":30,"include_failed_tests":true}`
  - `execute_code`: `{"action":"execute","code":"..."}` (keep short & verified; move repeated harnesses into `Assets/Fbt/Tools/Editor/`).
- Never call `execute_code` (especially `Camera.Render`), `refresh_unity`, and `run_tests` in parallel — concurrent shader compile + test runner crashes the editor natively.
- Recompiling during Play Mode breaks FishNet sockets (`ObjectDisposedException`): warn the user and stop Play Mode before `refresh_unity`; after a Play Mode domain reload or disposed-socket errors, restart the editor before entering Play again.
- MCP `manage_camera` screenshot with `camera` and `view_position` moves that camera permanently; omit `camera` or restore it.
- Failed compiles leave old assemblies testable: read compile errors and check the new test count.
- Play Mode pauses unfocused: set `EditorApplication.isPaused` + `EditorApplication.Step` in `execute_code`, then render a `Camera` to RT. Never start FishNet host from `execute_code` while paused (floods SendAsServer NREs and crashes next Play entry). Effects alone: `VfxPlayer.Play` with control points, no network.
- Multi-line commit messages: use `git commit -F` with a scratchpad file; piped here-strings fail.

## Source project

- Paths per machine live in `AGENTS.local.md` (Dota addon: Lua in game/scripts/vscripts, KV in game/scripts/npc, particles in content/particles, specs in CUSTOM_API.md & addon docs/ABILITIES.md; WC3 sources/extra VFX packs/CASC; ValveResourceFormat). `VfxImporter` reads `$env:FBT_DOTA_ADDON`, `$env:FBT_SOURCE2VIEWER_CLI`, `$env:FBT_DOTA_DIR`; `Wc3MdxImporter` reads `$env:FBT_WC3_MAP`, `$env:FBT_WC3_PACKS` (extra local WC3 VFX/model packs in `AGENTS.local.md`), `$env:FBT_WC3_CASC`, `$env:FBT_BLP_CLI`.
