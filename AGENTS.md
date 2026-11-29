# fbt_unity

Unity port of the Dota 2 custom game fate_balance_tendency (Fate heroes, many ported from a WC3 map).
Hero duels on skills, no creeps: closer to a fighting game than a MOBA. Friends-only host mode.

- Unity 6000.3.28f1 LTS, URP. Machine-specific paths live in `AGENTS.local.md` (gitignored).
- FishNet 4.7.3 (git tag), host mode. Server-authoritative simulation at 60 Hz.

@docs/STATUS.md

## The user

- Writes in Russian: answer in Russian, short; link files instead of retelling them.
- Make design decisions yourself and record them in docs/DECISIONS.md. Ask only when genuinely
  unsure or when a choice is hard to undo. VFX design (roadmap step 5) needs agreement first.
- Before porting an ability's effects from Dota (.vpcf import, new particle classes), ask whether
  to port them or whether the user will make the particles in Unity themselves.
- Visual and feel checks are the user's; logic is verified by tests. Give a short checklist for eyes.
- A port is finished before the user looks, not after. Read the whole reference (every field the
  source parses, every branch, the shader it feeds), then diff it against the port field by field
  and against real data files. Every field is either ported or a `shortcut:` named in the report.
- Delegate independent multi-module C# edits to writing subagents (`self`) with disjoint file scopes,
  keeping Unity MCP / scene operations centralized in the coordinator.
- Commit only when the user asks.
- Ports adapt numbers and conventions to this project; never copy Dota or WC3 values blindly. No
  reference videos: analysis comes from source code and data.
- Hybrid of two sources: WC3 map is the original; Dota addon is the user's copy bent by Dota's limits.
  - Mechanics (what a skill does, LVL, defenses, dashes) come from the Dota addon.
  - Staging comes from WC3: cast times, timings, pauses, animations and their rates, pose durations,
    facing during casts, camera shake (docs/WC3_IKKI.md for Ikki), etc.
  - Engine workarounds in Dota (Stop() keeping a turn, override timers cutting poses, CustomModel
    tricks) are not mechanics: look at what WC3 does instead.
  - Compare every ported skill with WC3, take the better one, and record choices in docs/DECISIONS.md.

## Architecture

Layers, enforced by asmdef references pointing down: `Fbt.Core` (pure C#, no UnityEngine) →
`Fbt.Net` (FishNet glue) → `Fbt.View` (Unity presentation); `Fbt.Tools` holds editor importers.
Numbers live in data, behavior in C#. Read matching section of docs/ARCHITECTURE.md before edits.

## Where knowledge lives (one place per fact)

- What code does: the code and its tests. A contract that can be a test should be one.
- Where we are, open threads: docs/STATUS.md (imported above, rewritten every session).
- Layer contracts and traps: .agents/rules/ (loaded automatically for matching files).
- Systems as they are now: docs/ARCHITECTURE.md. Public API index: `docs/API_INDEX.md`.
  VFX runtime: `docs/VFX_RUNTIME.md`. Why: docs/DECISIONS.md. Plan: docs/ROADMAP.md.
  Per-ability behavior: docs/ABILITIES.md. Uncommitted work: git (`git status --short`).
- Never agent memory: it lives outside the repo. At session/task end, run /handoff.
- `DocsFreshnessTests` checks every backticked identifier/path in this file, docs/ and
  .agents/rules/ plus `DocsFreshnessTests.ApiIndex_IsUpToDate`. Write exact code names.

## Working rules
- Use PowerShell, never the Bash tool (Git Bash is slow and stalls here).
- Check `docs/API_INDEX.md` and docs/ARCHITECTURE.md before writing helpers; extend existing facades.
- Smallest change that solves the task; keep `.cs` files ≤ 800 lines (target ≤ 700 via `partial` splits).
- Every new Core mechanic gets an EditMode test.
- Collaboration: feature branches (`feat/...`, `fix/...`), merge into `main` via PR/rebase; avoid
  parallel edits to `Assets/Scenes/SampleScene.unity`; update `docs/STATUS.md` on merge to `main`;
  do not commit noisy `ProjectSettings/` diffs.

## Unity editor: commands and traps

- Tests: Unity MCP run_tests, EditMode, assembly `Fbt.Core.Tests`; stop Play first.
- Never call `execute_code` (especially `Camera.Render`), `refresh_unity`, and `run_tests` in parallel
  in the same turn — concurrent shader compile + test runner crashes the editor natively.
- After editing scripts/packages: refresh_unity with compile=request, then read console for errors.
- Recompiling during Play Mode breaks FishNet sockets (ObjectDisposedException). Warn the user before
  refresh_unity if they are in Play Mode, then stop Play Mode.
- MCP manage_camera screenshot with `camera` and view_position moves that camera permanently; omit `camera` or restore it.
- Failed compiles leave old assemblies testable: read compile errors and check the new test count.
- Play Mode pauses unfocused: set EditorApplication.isPaused + Step() in execute_code, then render a Camera to RT.
  Never start FishNet host from execute_code while paused (floods SendAsServer NREs and crashes next Play entry).
  Effects alone: `VfxPlayer.Play` with control points, no network.
<!-- Created by ChatGPT/Codex. -->
- After a Play Mode domain reload or FishNet disposed-socket errors, restart the editor before entering Play again.
- Batchmode tests (editor closed; paths from `AGENTS.local.md`):
  `& '<Unity.exe>' -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Multi-line commit messages: use git commit -F with a scratchpad file; piped here-strings fail.
- Second player: Window → Multiplayer → Multiplayer Play Mode, enable Player 2, Play, Host in main,
  Join in Player 2. Latency: Network → TransportManager → Latency Simulator (resets on Stop).

## Source project

- Paths per machine live in `AGENTS.local.md` (Dota addon: Lua in game/scripts/vscripts, KV in
  game/scripts/npc, particles in content/particles, specs in CUSTOM_API.md & docs/ABILITIES.md;
  WC3 sources; ValveResourceFormat). `VfxImporter` reads env vars FBT_DOTA_ADDON,
  FBT_SOURCE2VIEWER_CLI, FBT_DOTA_DIR.
