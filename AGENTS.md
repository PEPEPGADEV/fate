# fbt_unity

Unity port of the Dota 2 custom game fate_balance_tendency (Fate heroes, many
ported from a WC3 map). Hero duels on skills, no creeps: closer to a fighting game than a
MOBA. Played with friends only: one player hosts, others join.

- Unity 6000.3.28f1 LTS, URP. Machine-specific paths live in `AGENTS.local.md` (gitignored).
- FishNet 4.7.3 (git tag), host mode. Server-authoritative simulation at 60 Hz.

@docs/STATUS.md

## The user

- Writes in Russian: answer in Russian, short; link files instead of retelling them.
- Make design decisions yourself and record them in docs/DECISIONS.md. Ask only when
  genuinely unsure or when a choice is hard to undo. VFX design (roadmap step 5) needs
  the user's agreement first.
- Before porting an ability's effects from Dota (.vpcf import, new particle classes), ask
  the user whether to port them or whether they will make the particles in Unity themselves.
- Visual and feel checks are the user's; logic is verified by tests. When something needs
  their eyes, give a short checklist of what to look at.
- A port is finished before the user looks, not after. Read the whole reference (every
  field the source parses, every branch, the shader it feeds), then diff it against the
  port field by field and against the real data files that use it. Every field is either
  ported or a `shortcut:` named in the report. The user's eyes are the last check, never
  the way to find what was skipped; they were angry when they had to point out misses twice.
- Commit only when the user asks.
- Ports adapt numbers and conventions to this project; never copy Dota or WC3 values
  blindly. No reference videos: analysis comes from source code and data.
- This game is a hybrid of the two sources, not a copy of either. The WC3 map is the
  original; the Dota addon is the user's copy of it, bent by Dota's limits.
  - Mechanics (what a skill does, LVL, defenses, dashes) come from the Dota addon: the user
    finds them better.
  - Staging comes from WC3: cast times, timings, pauses, animations and their rates, how
    long a pose runs, facing during casts, camera shake (docs/WC3_IKKI.md for Ikki), etc.
  - Anything in the Dota code that only exists to fit or fight the engine (Stop() keeping a
    turn, override timers cutting poses, CustomModel tricks) is not a mechanic: do not copy
    it; look at what WC3 does instead.
  - For every ported skill, compare it with WC3 on these points, take the better one, and
    record each choice in docs/DECISIONS.md. Ask the user only when it is a gameplay change.

## Architecture

Layers, enforced by asmdef references that only point down: `Fbt.Core` (pure C#, no
UnityEngine) → `Fbt.Net` (FishNet glue) → `Fbt.View` (Unity presentation); `Fbt.Tools`
holds editor importers. Numbers live in data, behavior in C#.
Read the matching section of docs/ARCHITECTURE.md before changing a system.

## Where knowledge lives (one place per fact)

- What code does: the code and its tests. A contract that can be a test should be one.
- Where we are, open threads: docs/STATUS.md (imported above, rewritten every session).
- Layer contracts and traps: .agents/rules/ (loaded automatically for matching files).
- Systems as they are now: docs/ARCHITECTURE.md. Public API index: `docs/API_INDEX.md`.
  VFX runtime: `docs/VFX_RUNTIME.md`. Why: docs/DECISIONS.md. Plan: docs/ROADMAP.md.
  Per-ability behavior: docs/ABILITIES.md (created with the first hero).
- Uncommitted work: git (`git status --short`).
- Never agent memory: it lives outside the repo.
- At the end of a session or a finished task, run /handoff.
- `DocsFreshnessTests` checks every backticked identifier/path in this file, docs/ and
  .agents/rules/ plus `DocsFreshnessTests.ApiIndex_IsUpToDate`. Write exact code names.

## Working rules
- Use PowerShell, never the Bash tool (Git Bash is slow and stalls here).
- Check `docs/API_INDEX.md` and docs/ARCHITECTURE.md before writing helpers or math; extend existing facades instead of duplicating.
- Smallest change that solves the task; keep `.cs` files ≤ 800 lines (target ≤ 700 via `partial` splits).
- Every new Core mechanic gets an EditMode test.
- Collaboration: work on feature branches (`feat/...`, `fix/...`), merge into `main` via PR/rebase;
  avoid parallel edits to `Assets/Scenes/SampleScene.unity` (prefer prefabs); update `docs/STATUS.md`
  when merging to `main` to avoid `/handoff` conflicts; do not commit noisy `ProjectSettings/` diffs.

## Unity editor: commands and traps

- Tests: Unity MCP run_tests, EditMode, assembly `Fbt.Core.Tests`; stop Play first.
- After editing scripts or packages: refresh_unity with compile=request, then read the
  console for errors. A new package's menus appear only after that recompile.
- Recompiling during Play Mode breaks FishNet sockets (ObjectDisposedException). The user
  often tests in Play Mode while you work: before refresh_unity, warn them that their
  running session will break, then stop Play Mode.
- MCP manage_camera screenshot with `camera` and view_position moves that camera and
  leaves it there. For a look at a model, omit `camera` or put the camera back.
- Failed compiles leave old assemblies testable: read compile errors and check the new test count.
- Play Mode does not advance frames while the editor window is unfocused. To smoke-test
  at runtime, set EditorApplication.isPaused and call EditorApplication.Step() in MCP
  execute_code, then Camera.Render into a RenderTexture and save a PNG. Logic still goes
  in EditMode tests. Never start the FishNet host from execute_code while paused: FishNet
  floods NullReferenceExceptions (TransportManager SendAsServer). The next Play Mode entry
  then crashed the editor natively, twice (2026-11-09). Effects alone: `VfxPlayer.Play`
  with the control points the game sets, no network.
<!-- Created by ChatGPT/Codex. -->
- After a Play Mode domain reload or FishNet disposed-socket errors, restart the editor
  before entering Play again. Re-entry crashed a native job worker on 2026-11-11;
  the stack did not identify an E script. Finish asset/report imports before runtime checks.
- Batchmode tests (editor closed; paths from `AGENTS.local.md`):
  `& '<Unity.exe>' -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Multi-line commit messages: use git commit -F with a scratchpad file; piped here-strings fail.
- Second player: Window → Multiplayer → Multiplayer Play Mode, enable Player 2, Play,
  Host in the main window, Join in Player 2. Latency: in Play Mode, Network object →
  TransportManager → Latency Simulator (runtime component, resets on Stop).

## Source project

- Paths per machine live in `AGENTS.local.md` (Dota addon: Lua in game/scripts/vscripts, KV in
  game/scripts/npc, particles in content/particles, specs in CUSTOM_API.md & docs/ABILITIES.md;
  WC3 sources; ValveResourceFormat). `VfxImporter` reads env vars FBT_DOTA_ADDON,
  FBT_SOURCE2VIEWER_CLI, FBT_DOTA_DIR.
