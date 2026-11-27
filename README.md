# fbt_unity

Unity port of the Dota 2 custom game `fate_balance_tendency` (Fate hero duels, server-authoritative 60 Hz simulation on FishNet).

## Setup

1. Install **Git LFS** before cloning (binary assets `.fbx`, `.png`, `.mp3`, `.wav` live in LFS):
   ```powershell
   git lfs install
   git clone https://github.com/PEPEPGADEV/fate.git
   ```
2. Open in **Unity 6000.3.28f1 LTS** (URP). Packages (FishNet, Unity MCP) install automatically from `Packages/manifest.json`.
3. **Antigravity + Unity MCP:** `.mcp.json` connects to `http://localhost:8080/mcp` (start MCP bridge in Unity via `Window -> MCP for Unity`). Project rules load from `AGENTS.md` and `.agents/rules/`.
4. **Local machine paths (optional):** create a gitignored `AGENTS.local.md` in the repo root with your local paths (Unity Editor, Dota addon, WC3 sources, ValveResourceFormat). If you run `Fbt -> VFX -> Import Particles`, set env vars `FBT_DOTA_ADDON`, `FBT_SOURCE2VIEWER_CLI`, and `FBT_DOTA_DIR`.

## Tests & Workflow

- Run EditMode tests (`Fbt.Core.Tests`) from Unity Test Runner or via Unity MCP (`run_tests`, stop Play Mode first). `DocsFreshnessTests` checks that backticked code identifiers and repo paths in `AGENTS.md`, `docs/`, and `.agents/rules/` stay valid.
- Work in feature branches (`feat/...`, `fix/...`) and merge into `main`. Avoid editing `Assets/Scenes/SampleScene.unity` simultaneously (prefer prefabs), and update `docs/STATUS.md` when merging to `main`.
