# fbt_unity

Unity port of the Dota 2 custom game fate_balance_tendency (Fate heroes, many ported from a WC3 map).
Hero duels on skills, no creeps: closer to a fighting game than a MOBA. Friends-only host mode.

- Unity 6000.3.28f1 LTS, URP. Machine-specific paths live in `AGENTS.local.md` (gitignored).
- FishNet 4.7.3 (git tag), host mode. Server-authoritative simulation at 60 Hz.

@[docs/STATUS.md](docs/STATUS.md)

## The user

- Writes in Russian: answer in Russian, short; link files instead of retelling them.
- Make design decisions yourself and record them in `docs/DECISIONS.md`. Ask only when genuinely
  unsure or when a choice is hard to undo. VFX design (roadmap step 5) needs agreement first.
- Before porting an ability's effects from Dota (.vpcf import, new particle classes), ask whether
  to port them or whether the user will make the particles in Unity themselves.
- Visual, feel, HUD, and presentation checks are the user's; write tests only for critical logic. Give a short checklist for eyes.
- A port is finished before the user looks, not after. Read the whole reference (every field the
  source parses, every branch, the shader it feeds), then diff it against the port field by field
  and against real data files. Every field is either ported or a `shortcut:` named in the report.
- Delegate independent multi-module C# edits to writing subagents (`self`) with disjoint file scopes
  (explicitly naming the `.agents/rules` file and `docs/ARCHITECTURE.md` section each must read),
  keeping Unity MCP / scene operations centralized in the coordinator.
- Commit only when the user asks.
- Ports adapt numbers and conventions to this project; never copy Dota or WC3 values blindly. No
  reference videos: analysis comes from source code and data.
- Hybrid of two sources: WC3 map is the original; Dota addon is the user's copy bent by Dota's limits.
  - Mechanics (what a skill does, LVL, defenses, dashes) come from the Dota addon.
  - Staging comes from WC3: cast times, timings, pauses, animations and their rates, pose durations,
    facing during casts, camera shake (`docs/WC3_IKKI.md` for Ikki), etc.
  - Engine workarounds in Dota (Stop() keeping a turn, override timers cutting poses, CustomModel
    tricks) are not mechanics: look at what WC3 does instead.
  - Compare every ported skill with WC3, take the better one, and record choices in `docs/DECISIONS.md`.

## Architecture

Layers, enforced by asmdef references pointing down: `Fbt.Core` (pure C#, no UnityEngine) →
`Fbt.Vfx` (pure C# particle/MDX runtime) & `Fbt.Net` (FishNet glue) → `Fbt.View` (Unity presentation);
`Fbt.Tools` holds editor importers; `Fbt.Core.Tests` and `Fbt.View.Tests` hold EditMode tests.
Numbers live in data, behavior in C#. Read matching section of `docs/ARCHITECTURE.md` before edits.

## Where knowledge lives (one place per fact)

- At task start: if `docs/STATUS.md` is not expanded inline above, read it and run `git status --short`.
- What code does: the code (plus tests for critical invariants).
- Layer contracts and traps: `.agents/rules` (glob-triggered per layer; subagents must read theirs explicitly).
- Systems as they are now: `docs/ARCHITECTURE.md`. Public API index: `docs/API_INDEX.md`.
  VFX runtime: `docs/VFX_RUNTIME.md`. Why: `docs/DECISIONS.md`. Plan: `docs/ROADMAP.md`.
  Per-ability behavior: `docs/ABILITIES.md`. Never agent memory: at session/task end, run `/handoff`.
- `DocsFreshnessTests` checks every backticked identifier/path/filename in `AGENTS.md`, `README.md`,
  `docs/`, and `.agents/` plus `DocsFreshnessTests.ApiIndex_IsUpToDate`. Write exact code names.

## Working rules

- Use PowerShell, never the Bash tool (Git Bash is slow and stalls here).
- Check `docs/API_INDEX.md` and `docs/ARCHITECTURE.md` before writing helpers; extend existing facades.
- Smallest change that solves the task; keep `.cs` files ≤ 800 lines (target ≤ 700 via `partial` splits).
- Write EditMode tests only for critical logic: netcode/snapshot sync, prediction, core combat/tick-order
  invariants, nav/FoW geometry, and complex multi-step Core mechanics prone to silent regressions. Skip new
  tests for View/HUD/VFX/animation presentation or trivial tweaks unless asked.
- After finishing a feature, fix, or architectural/tool change, proactively update `docs/STATUS.md` and
  affected docs (`docs/DECISIONS.md`, `docs/ARCHITECTURE.md`, `docs/VFX_RUNTIME.md`, `docs/ROADMAP.md`,
  `docs/ABILITIES.md`, `.agents/rules`) without waiting for `/handoff` (keep `/handoff` for full end-of-session
  trimming and test verification).
- Collaboration: feature branches (`feat/...`, `fix/...`), merge into `main` via PR/rebase; avoid
  parallel edits to `Assets/Scenes/Fuyuki.unity` (`Assets/Scenes/SampleScene.unity` is fallback);
  update `docs/STATUS.md` on merge to `main`; do not commit noisy `ProjectSettings/` diffs.

## Unity editor: commands and traps

- Targeted tests (stop Play Mode first):
  - During edits: batch script edits, run `refresh_unity` (`compile=request`, `scope=scripts`), check
    `read_console`, and run only directly affected fixtures (`run_tests` with `group_names=["..."]` +
    `get_test_job`, `wait_timeout=30`, `include_failed_tests=true`). Skip test runs on pure View/VFX/HUD edits.
  - Before finishing / `/handoff`: run affected critical fixtures + `DocsFreshnessTests` (run full
    `Fbt.Core.Tests` when shared `Fbt.Core`/netcode plumbing changed; `Fbt/Docs/Regenerate API Index` if facades changed).
- Never call `execute_code` (especially `Camera.Render`), `refresh_unity`, and `run_tests` in parallel
  in the same turn — concurrent shader compile + test runner crashes the editor natively.
- Recompiling during Play Mode breaks FishNet sockets (`ObjectDisposedException`). Warn the user before
  `refresh_unity` if they are in Play Mode, then stop Play Mode.
- MCP `manage_camera` screenshot with `camera` and `view_position` moves that camera permanently; omit `camera` or restore it.
- Failed compiles leave old assemblies testable: read compile errors and check the new test count.
- Play Mode pauses unfocused: set `EditorApplication.isPaused` + `EditorApplication.Step` in `execute_code`, then render a `Camera` to RT.
  Never start FishNet host from `execute_code` while paused (floods SendAsServer NREs and crashes next Play entry).
  Effects alone: `VfxPlayer.Play` with control points, no network.
- After a Play Mode domain reload or FishNet disposed-socket errors, restart the editor before entering Play again.
- Batchmode tests (editor closed; paths from `AGENTS.local.md`):
  `& '<Unity.exe>' -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Multi-line commit messages: use `git commit -F` with a scratchpad file; piped here-strings fail.
- Second player: Window → Multiplayer → Multiplayer Play Mode, enable Player 2, Play, Host in main,
  Join in Player 2. Latency: Network → `TransportManager` → Latency Simulator (resets on Stop).

## Source project

- Paths per machine live in `AGENTS.local.md` (Dota addon: Lua in game/scripts/vscripts, KV in
  game/scripts/npc, particles in content/particles, specs in CUSTOM_API.md & `docs/ABILITIES.md`;
  WC3 sources/CASC; ValveResourceFormat). `VfxImporter` reads `$env:FBT_DOTA_ADDON`,
  `$env:FBT_SOURCE2VIEWER_CLI`, `$env:FBT_DOTA_DIR`; `Wc3MdxImporter` reads `$env:FBT_WC3_MAP`,
  `$env:FBT_WC3_CASC`, `$env:FBT_BLP_CLI`.
