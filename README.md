# fbt_unity

Unity port of the Dota 2 custom game `fate_balance_tendency` (Fate hero duels, server-authoritative 60 Hz simulation on FishNet).

## Setup

1. Install **Git LFS** before cloning (binary assets `.fbx`, `.png`, `.mp3`, `.wav` live in LFS):
   ```powershell
   git lfs install
   git clone https://github.com/PEPEPGADEV/fate.git
   ```
2. Open in **Unity 6000.3.28f1 LTS** (URP). Packages (FishNet, Unity MCP) install automatically from `Packages/manifest.json`.
3. **Antigravity + Unity MCP:** `.mcp.json` connects to `http://localhost:8080/mcp` (start MCP bridge in Unity via `Window -> MCP for Unity`). Project rules load from `AGENTS.md` and `.agents/rules`.
4. **Local machine paths (optional):** create a gitignored `AGENTS.local.md` in the repo root with your local paths (Unity Editor, Dota addon, WC3 sources/extra VFX packs/CASC, ValveResourceFormat). `VfxImporter` reads `$env:FBT_DOTA_ADDON`, `$env:FBT_SOURCE2VIEWER_CLI`, `$env:FBT_DOTA_DIR`; `Wc3MdxImporter` reads `$env:FBT_WC3_MAP`, `$env:FBT_WC3_PACKS`, `$env:FBT_WC3_CASC`, `$env:FBT_BLP_CLI`.

## Tests & Workflow

- EditMode tests (`Fbt.Core.Tests` and `Fbt.View.Tests`) run from Unity Test Runner or via Unity MCP (`run_tests`, stop Play Mode first). New tests cover critical logic only (netcode/snapshot sync, prediction, core combat/nav invariants, complex Core state machines); run affected fixtures + `DocsFreshnessTests` (`group_names`) before finishing, and full `Fbt.Core.Tests` only on shared Core/netcode changes. `DocsFreshnessTests` checks backticked code identifiers and repo paths in `AGENTS.md`, `README.md`, `docs/`, and `.agents/`.
- **Local multiplayer testing:** `Window -> Multiplayer -> Multiplayer Play Mode`, enable Player 2, press Play, Host in main editor and Join in Player 2. Simulated latency: Network -> `TransportManager` -> Latency Simulator (resets on Stop).
- Work in feature branches (`feat/...`, `fix/...`) and merge into `main`. Avoid editing `Assets/Scenes/Fuyuki.unity` simultaneously (prefer C# map builders and layer prefabs), and update `docs/STATUS.md` when merging to `main`.
