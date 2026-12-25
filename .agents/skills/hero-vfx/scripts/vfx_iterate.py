"""Reusable autonomous multi-iteration VFX workflow for fbt_unity (run_workflow).

Designed for long unattended runs (1-3 hours) with high token budgets while
respecting every fbt_unity / Unity constraint:
  - Parallel cheap scouts (`flash`, read-only `research`) map hero animations,
    VFX catalog assets (WC3 .mdx / Dota .vpcf / SkillFxLayer), and audit hooks.
  - Strict single-writer Unity MCP discipline: every C# edit, `refresh_unity`,
    and `VisualAuditArena` render runs strictly sequentially (never parallel).
  - Zero context drift & zero self-bias: every build iteration and every critic
    runs in a fresh isolated conversation. Critics are read-only `research`
    agents on `inherit` (e.g. Gemini 4 Neon Extra High) that see ONLY rendered
    PNGs + style brief + A/B benchmark — never the author's code or reasoning.
  - Safe scoped snapshots: saves/restores ONLY hero-scoped files under
    `Assets/Fbt/...` into `Logs/VfxWorkflow/<run_id>/snapshots/` without ever
    running `git reset --hard`, `git commit`, or touching unrelated dirty files.
  - Optional Best-of-N style tournament on `anchor_skill`, followed by
    iterative polish with automatic tier-switch breaker on stagnation and
    automatic best-score rollback on regression.

Example `run_workflow` call:
    run_workflow(
        ScriptPath="h:/fbt_unity/.agents/skills/hero-vfx/scripts/vfx_iterate.py",
        Description="Ryougi Shiki VFX autonomous polish",
        Args={
            "hero": "RyougiShiki",
            "skills": ["R", "Q", "W", "E", "D", "T", "AA"],
            "anchor_skill": "R",
            "style_brief": (
                "Ryougi Shiki (Kara no Kyoukai / MBAACC): crisp razor-clean "
                "tanto slashes in icy steel-cyan + crimson death-line accents "
                "and brief ChromaticSever impact punctuation. Tier 2 "
                "SkillFxLayer brushwork + curated Tier 1 .mdx/.vpcf accents; "
                "strictly NO procedural neon rings, cones, donuts, or bloom soup."
            ),
            "benchmark": "ValencinaFx Q1",
            "tournament_concepts": 2,
            "max_iterations_per_skill": 4,
            "pass_score": 8.2,
            "critics_per_round": 2,
            "scout_model": "flash",
            "author_model": "inherit",
            "critic_model": "inherit",
            "max_seconds": 9000,
            "max_agents": 80,
            "dry_run": False,
        },
    )
"""

import json
import os
import shutil
import time
from datetime import datetime
from pathlib import Path

# ── Configuration & Defaults ────────────────────────────────────────────────

RAW_ARGS = dict(globals().get("args") or {})
WORKSPACE = Path(WORKSPACES[0]).resolve() if WORKSPACES else Path.cwd().resolve()
ALLOWED_SCOPE_ROOT = (WORKSPACE / "Assets" / "Fbt").resolve()

HERO = str(RAW_ARGS.get("hero", "")).strip()
if not HERO:
    raise ValueError("Missing required Args['hero'] (e.g. 'RyougiShiki').")

SKILLS = [str(s).strip() for s in (RAW_ARGS.get("skills") or []) if str(s).strip()]
if not SKILLS:
    raise ValueError("Missing required Args['skills'] (non-empty list, e.g. ['R'] or ['R','Q','W','E','D','T','AA']).")

ANCHOR_SKILL = str(RAW_ARGS.get("anchor_skill") or SKILLS[0]).strip()
if ANCHOR_SKILL not in SKILLS:
    SKILLS = [ANCHOR_SKILL] + SKILLS

STYLE_BRIEF = str(RAW_ARGS.get("style_brief", "")).strip()
if not STYLE_BRIEF:
    raise ValueError("Missing required Args['style_brief'] describing aesthetic direction, palette, and prohibitions.")

BENCHMARK = str(RAW_ARGS.get("benchmark") or "ValencinaFx Q1").strip()
EXTRA_CONTEXT_PATHS = [str(p).strip() for p in (RAW_ARGS.get("extra_context_paths") or []) if str(p).strip()]

DEFAULT_SCOPED_PATHS = [
    f"Assets/Fbt/View/Heroes/{HERO}",
    f"Assets/Fbt/View/Resources/Vfx/{HERO}",
    f"Assets/Fbt/Tools/Editor/{HERO}VfxAudit.cs",
]
SCOPED_PATHS = [str(p).replace("\\", "/").strip("/") for p in (RAW_ARGS.get("scoped_paths") or DEFAULT_SCOPED_PATHS)]
if not SCOPED_PATHS:
    raise ValueError("Args['scoped_paths'] cannot be empty.")

# Enforce strict safety boundary: snapshots/rollbacks may only touch files under Assets/Fbt/.
for _sp in SCOPED_PATHS:
    _resolved = (WORKSPACE / _sp).resolve()
    try:
        _resolved.relative_to(ALLOWED_SCOPE_ROOT)
    except ValueError as _err:
        raise ValueError(f"Unsafe scoped_path '{_sp}': must stay inside Assets/Fbt/.") from _err

TOURNAMENT_CONCEPTS = max(1, min(3, int(RAW_ARGS.get("tournament_concepts", 2))))
MAX_ITERATIONS = max(1, min(8, int(RAW_ARGS.get("max_iterations_per_skill", 4))))
PASS_SCORE = float(RAW_ARGS.get("pass_score", 8.2))
STALL_THRESHOLD = float(RAW_ARGS.get("stall_threshold", 0.3))
CRITICS_PER_ROUND = max(1, min(2, int(RAW_ARGS.get("critics_per_round", 2))))

SCOUT_MODEL = str(RAW_ARGS.get("scout_model") or "flash").strip()
AUTHOR_MODEL = str(RAW_ARGS.get("author_model") or "inherit").strip()
CRITIC_MODEL = str(RAW_ARGS.get("critic_model") or "inherit").strip()

MAX_SECONDS = max(120, int(RAW_ARGS.get("max_seconds", 9000)))
MAX_TOKENS = RAW_ARGS.get("max_tokens", None)
if MAX_TOKENS is not None:
    MAX_TOKENS = int(MAX_TOKENS)
MAX_AGENTS = max(6, int(RAW_ARGS.get("max_agents", 80)))
DRY_RUN = bool(RAW_ARGS.get("dry_run", False))
RUN_FINAL_COHESION = bool(RAW_ARGS.get("run_final_cohesion", True))

RUN_STAMP = datetime.now().strftime("%Y%m%d_%H%M%S")
OUT_DIR = WORKSPACE / "Logs" / "VfxWorkflow" / f"{HERO}_{RUN_STAMP}"
RENDERS_DIR = OUT_DIR / "renders"
SNAPSHOTS_DIR = OUT_DIR / "snapshots"
OUT_DIR.mkdir(parents=True, exist_ok=True)
RENDERS_DIR.mkdir(parents=True, exist_ok=True)
SNAPSHOTS_DIR.mkdir(parents=True, exist_ok=True)


# ── Helpers: Paths, PNG Validation, Scoped Snapshots, Reports ───────────────

def _file_link(path_str: str, label: str = None) -> str:
    p = Path(path_str).resolve()
    uri = "file:///" + str(p).replace("\\", "/")
    return f"[{label or p.name}]({uri})"


def _is_valid_png(path_str: str) -> bool:
    if not path_str:
        return False
    p = Path(path_str)
    if not p.is_file():
        return False
    try:
        if p.stat().st_size < 1024:
            return False
        with p.open("rb") as fh:
            return fh.read(8) == b"\x89PNG\r\n\x1a\n"
    except OSError:
        return False


def _sanitize_slug(text: str) -> str:
    out = "".join(ch if ch.isalnum() or ch in ("-", "_") else "_" for ch in str(text))
    return out.strip("_") or "item"


class SnapshotManager:
    """Saves and restores ONLY files inside SCOPED_PATHS (+ .meta sidecars).

    Never runs git reset/checkout/commit and never touches unrelated workspace
    files such as ProjectSettings/, PC_RPAsset.asset, or other heroes.
    """

    def __init__(self, workspace: Path, scoped_paths: list, snapshots_root: Path):
        self.workspace = workspace
        self.scoped_paths = scoped_paths
        self.snapshots_root = snapshots_root

    def _collect_rel_files(self) -> list:
        found = set()
        for rel in self.scoped_paths:
            target = self.workspace / rel
            if target.is_dir():
                for child in target.rglob("*"):
                    if child.is_file():
                        found.add(child.relative_to(self.workspace).as_posix())
            elif target.is_file():
                found.add(target.relative_to(self.workspace).as_posix())
            meta = Path(str(target) + ".meta")
            if meta.is_file():
                found.add(meta.relative_to(self.workspace).as_posix())
        return sorted(found)

    def save(self, name: str) -> dict:
        snap_dir = self.snapshots_root / _sanitize_slug(name)
        files_root = snap_dir / "files"
        if snap_dir.exists():
            shutil.rmtree(snap_dir)
        files_root.mkdir(parents=True, exist_ok=True)

        rel_files = self._collect_rel_files()
        entries = []
        for rel in rel_files:
            src = self.workspace / rel
            dst = files_root / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
            entries.append({"path": rel, "size": src.stat().st_size})

        manifest = {
            "name": name,
            "saved_at": datetime.now().isoformat(timespec="seconds"),
            "scoped_paths": self.scoped_paths,
            "files": entries,
        }
        (snap_dir / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
        return manifest

    def restore(self, name: str) -> dict:
        snap_dir = self.snapshots_root / _sanitize_slug(name)
        manifest_path = snap_dir / "manifest.json"
        if not manifest_path.is_file():
            raise FileNotFoundError(f"Snapshot '{name}' not found at {manifest_path}")
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        keep_set = {e["path"] for e in manifest["files"]}

        removed = []
        for cur_rel in self._collect_rel_files():
            if cur_rel not in keep_set:
                target = self.workspace / cur_rel
                if target.is_file():
                    target.unlink()
                    removed.append(cur_rel)

        # Prune newly created empty subdirectories inside scoped directories (+ their .meta).
        for rel in self.scoped_paths:
            root_dir = self.workspace / rel
            if not root_dir.is_dir():
                continue
            for sub in sorted((p for p in root_dir.rglob("*") if p.is_dir()), key=lambda p: len(p.parts), reverse=True):
                if not any(sub.iterdir()):
                    sub.rmdir()
                    sub_meta = Path(str(sub) + ".meta")
                    if sub_meta.is_file():
                        sub_meta.unlink()

        restored = []
        files_root = snap_dir / "files"
        for rel in sorted(keep_set):
            src = files_root / rel
            dst = self.workspace / rel
            if src.is_file():
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(src, dst)
                restored.append(rel)

        return {"restored": len(restored), "removed": len(removed)}

    def write_restore_ps1(self, out_dir: Path, snapshot_name: str = "baseline") -> Path:
        snap_dir = self.snapshots_root / _sanitize_slug(snapshot_name)
        script_path = out_dir / f"restore_{_sanitize_slug(snapshot_name)}.ps1"
        scoped_ps = ", ".join(f'"{p}"' for p in self.scoped_paths)
        content = f"""# Restores ONLY the scoped hero VFX files back to snapshot '{snapshot_name}'.
$ErrorActionPreference = 'Stop'
$Workspace = '{str(self.workspace)}'
$SnapDir = '{str(snap_dir)}'
$Manifest = Get-Content (Join-Path $SnapDir 'manifest.json') -Raw | ConvertFrom-Json
$Keep = @{{}}
foreach ($f in $Manifest.files) {{ $Keep[$f.path] = $true }}

$Scoped = @({scoped_ps})
foreach ($rel in $Scoped) {{
    $full = Join-Path $Workspace $rel
    if (Test-Path $full -PathType Container) {{
        Get-ChildItem $full -Recurse -File | ForEach-Object {{
            $r = $_.FullName.Substring($Workspace.Length + 1).Replace('\\', '/')
            if (-not $Keep.ContainsKey($r)) {{ Remove-Item $_.FullName -Force }}
        }}
    }} elseif (Test-Path $full -PathType Leaf) {{
        $r = $rel.Replace('\\', '/')
        if (-not $Keep.ContainsKey($r)) {{ Remove-Item $full -Force }}
    }}
    $meta = "$full.meta"
    if (Test-Path $meta -PathType Leaf) {{
        $rm = ($rel + '.meta').Replace('\\', '/')
        if (-not $Keep.ContainsKey($rm)) {{ Remove-Item $meta -Force }}
    }}
}}
foreach ($f in $Manifest.files) {{
    $src = Join-Path (Join-Path $SnapDir 'files') $f.path
    $dst = Join-Path $Workspace $f.path
    New-Item -ItemType Directory -Force -Path (Split-Path $dst -Parent) | Out-Null
    Copy-Item $src $dst -Force
}}
Write-Host "Restored $($Manifest.files.Count) scoped files from snapshot '{snapshot_name}'."
"""
        script_path.write_text(content, encoding="utf-8")
        return script_path


# ── JSON Schemas ────────────────────────────────────────────────────────────

SCOUT_HERO_SCHEMA = {
    "type": "object",
    "properties": {
        "hero_files": {"type": "array", "items": {"type": "string"}},
        "model_fbx_path": {"type": "string"},
        "skills": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "skill": {"type": "string"},
                    "mechanics_summary": {"type": "string"},
                    "animation_clips_and_timings": {"type": "string"},
                    "weapon_reach_and_anchor": {"type": "string"},
                    "sim_events_or_hooks": {"type": "string"},
                },
                "required": ["skill", "mechanics_summary", "animation_clips_and_timings", "weapon_reach_and_anchor", "sim_events_or_hooks"],
            },
        },
        "existing_vfx_assets": {"type": "array", "items": {"type": "string"}},
        "constraints": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["hero_files", "model_fbx_path", "skills", "existing_vfx_assets", "constraints"],
}

SCOUT_ASSETS_SCHEMA = {
    "type": "object",
    "properties": {
        "tier1_candidates": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "asset_path": {"type": "string"},
                    "source_sheet": {"type": "string"},
                    "visual_look": {"type": "string"},
                    "best_for_skills": {"type": "array", "items": {"type": "string"}},
                },
                "required": ["asset_path", "source_sheet", "visual_look", "best_for_skills"],
            },
        },
        "tier2_skillfx_resources": {"type": "array", "items": {"type": "string"}},
        "tier3_shared_shaders": {"type": "array", "items": {"type": "string"}},
        "notes": {"type": "string"},
    },
    "required": ["tier1_candidates", "tier2_skillfx_resources", "tier3_shared_shaders", "notes"],
}

SCOUT_AUDIT_SCHEMA = {
    "type": "object",
    "properties": {
        "benchmark_files": {"type": "array", "items": {"type": "string"}},
        "benchmark_capture_recipe": {"type": "string"},
        "audit_harness_path": {"type": "string"},
        "audit_pattern_notes": {"type": "string"},
    },
    "required": ["benchmark_files", "benchmark_capture_recipe", "audit_harness_path", "audit_pattern_notes"],
}

ART_PLAN_SCHEMA = {
    "type": "object",
    "properties": {
        "visual_language": {
            "type": "object",
            "properties": {
                "core_motif": {"type": "string"},
                "palette_5_stop_linear": {"type": "string"},
                "contrast_rules": {"type": "string"},
                "layer_budget_rule": {"type": "string"},
                "forbidden_patterns": {"type": "array", "items": {"type": "string"}},
            },
            "required": ["core_motif", "palette_5_stop_linear", "contrast_rules", "layer_budget_rule", "forbidden_patterns"],
        },
        "anchor_proposals": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "name": {"type": "string"},
                    "primary_tier": {"type": "string"},
                    "assets_and_shaders": {"type": "array", "items": {"type": "string"}},
                    "composition_plan": {"type": "string"},
                    "why_distinct": {"type": "string"},
                },
                "required": ["name", "primary_tier", "assets_and_shaders", "composition_plan", "why_distinct"],
            },
        },
        "skill_specs": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "skill": {"type": "string"},
                    "tier": {"type": "string"},
                    "primary_silhouette": {"type": "string"},
                    "impact_accent": {"type": "string"},
                    "micro_detail": {"type": "string"},
                    "assets_to_use": {"type": "array", "items": {"type": "string"}},
                    "beat_timings_sec": {"type": "string"},
                    "cleanup_tail_sec": {"type": "string"},
                },
                "required": ["skill", "tier", "primary_silhouette", "impact_accent", "micro_detail", "assets_to_use", "beat_timings_sec", "cleanup_tail_sec"],
            },
        },
    },
    "required": ["visual_language", "anchor_proposals", "skill_specs"],
}

BUILD_RESULT_SCHEMA = {
    "type": "object",
    "properties": {
        "compile_ok": {"type": "boolean"},
        "console_errors": {"type": "array", "items": {"type": "string"}},
        "tier_used": {"type": "string"},
        "assets_used": {"type": "array", "items": {"type": "string"}},
        "modified_files": {"type": "array", "items": {"type": "string"}},
        "pngs": {
            "type": "object",
            "properties": {
                "strip_day": {"type": "string"},
                "strip_night": {"type": "string"},
                "ab_benchmark": {"type": "string"},
                "hd_peak": {"type": "string"},
            },
            "required": ["strip_day", "strip_night", "ab_benchmark", "hd_peak"],
        },
        "changes_summary": {"type": "string"},
        "self_check_notes": {"type": "string"},
    },
    "required": ["compile_ok", "console_errors", "tier_used", "assets_used", "modified_files", "pngs", "changes_summary", "self_check_notes"],
}

CRITIC_SCHEMA = {
    "type": "object",
    "properties": {
        "critic_role": {"type": "string"},
        "score": {"type": "number"},
        "readability_ok": {"type": "boolean"},
        "no_programmer_art": {"type": "boolean"},
        "anchored_and_clean_tail": {"type": "boolean"},
        "holds_up_vs_benchmark": {"type": "boolean"},
        "strengths": {"type": "array", "items": {"type": "string"}},
        "fatal_flaws": {"type": "array", "items": {"type": "string"}},
        "concrete_fixes": {"type": "array", "items": {"type": "string"}},
        "verdict": {"type": "string", "enum": ["pass", "tune", "switch_tier"]},
        "suggested_pivot": {"type": "string"},
    },
    "required": [
        "critic_role", "score", "readability_ok", "no_programmer_art",
        "anchored_and_clean_tail", "holds_up_vs_benchmark", "strengths",
        "fatal_flaws", "concrete_fixes", "verdict", "suggested_pivot",
    ],
}

JUDGE_SCHEMA = {
    "type": "object",
    "properties": {
        "winner_index": {"type": "integer"},
        "rankings": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "concept_index": {"type": "integer"},
                    "score": {"type": "number"},
                    "summary": {"type": "string"},
                },
                "required": ["concept_index", "score", "summary"],
            },
        },
        "rationale": {"type": "string"},
        "carryover_fixes": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["winner_index", "rankings", "rationale", "carryover_fixes"],
}

FINAL_VERIFY_SCHEMA = {
    "type": "object",
    "properties": {
        "compile_ok": {"type": "boolean"},
        "console_errors": {"type": "array", "items": {"type": "string"}},
        "kit_sheet_png": {"type": "string"},
        "docs_freshness_passed": {"type": "boolean"},
        "notes": {"type": "string"},
    },
    "required": ["compile_ok", "console_errors", "kit_sheet_png", "docs_freshness_passed", "notes"],
}

FINAL_COHESION_SCHEMA = {
    "type": "object",
    "properties": {
        "overall_score": {"type": "number"},
        "kit_cohesion_ok": {"type": "boolean"},
        "strongest_skills": {"type": "array", "items": {"type": "string"}},
        "remaining_polish_items": {"type": "array", "items": {"type": "string"}},
        "play_mode_checklist": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["overall_score", "kit_cohesion_ok", "strongest_skills", "remaining_polish_items", "play_mode_checklist"],
}


# ── State & Report Persistence ──────────────────────────────────────────────

STATE = {
    "hero": HERO,
    "skills": SKILLS,
    "anchor_skill": ANCHOR_SKILL,
    "benchmark": BENCHMARK,
    "style_brief": STYLE_BRIEF,
    "scoped_paths": SCOPED_PATHS,
    "models": {"scout": SCOUT_MODEL, "author": AUTHOR_MODEL, "critic": CRITIC_MODEL},
    "started_at": datetime.now().isoformat(timespec="seconds"),
    "status": "running",
    "tournament": None,
    "skill_results": {},
    "final_verify": None,
    "final_cohesion": None,
}


def write_state_and_report(elapsed_sec: float = 0.0, tok_info: dict = None):
    STATE["updated_at"] = datetime.now().isoformat(timespec="seconds")
    STATE["elapsed_sec"] = round(elapsed_sec, 1)
    if tok_info:
        STATE["tokens_used"] = tok_info
    (OUT_DIR / "state.json").write_text(json.dumps(STATE, indent=2, ensure_ascii=False), encoding="utf-8")

    lines = [
        f"# VFX Autonomous Workflow Report — {HERO}",
        "",
        f"- **Status:** `{STATE['status']}` | **Elapsed:** `{elapsed_sec / 60.0:.1f} min`",
        f"- **Skills:** `{', '.join(SKILLS)}` (anchor: `{ANCHOR_SKILL}`)",
        f"- **Benchmark:** `{BENCHMARK}`",
        f"- **Models:** scouts=`{SCOUT_MODEL}`, author=`{AUTHOR_MODEL}`, critics=`{CRITIC_MODEL}`",
        f"- **Scoped rollback:** `{OUT_DIR / 'restore_baseline.ps1'}`",
    ]
    if tok_info:
        lines.append(
            f"- **Tokens:** total=`{tok_info.get('total_tokens', 0):,}` "
            f"(in=`{tok_info.get('input_tokens', 0):,}`, out=`{tok_info.get('output_tokens', 0):,}`, "
            f"cache_read=`{tok_info.get('cache_read_tokens', 0):,}`)"
        )
    lines += ["", "## Style Brief", "", STYLE_BRIEF, ""]

    if STATE["tournament"]:
        t = STATE["tournament"]
        lines += [f"## Anchor Tournament (`{ANCHOR_SKILL}`)", ""]
        lines.append(f"- **Winner:** Concept #{t.get('winner_index')} — {t.get('winner_name', '?')}")
        if t.get("rationale"):
            lines.append(f"- **Rationale:** {t['rationale']}")
        lines.append("")
        for c in t.get("concepts", []):
            pngs = c.get("pngs") or {}
            links = " | ".join(_file_link(v, k) for k, v in pngs.items() if _is_valid_png(v))
            lines.append(
                f"  - Concept #{c['index']} (**{c['name']}**, `{c.get('tier_used', '?')}`): "
                f"avg=`{c.get('avg_score', 0.0):.2f}` — {links or 'no valid PNGs'}"
            )
        lines.append("")

    lines += ["## Per-Skill Results", ""]
    for sk in SKILLS:
        sr = STATE["skill_results"].get(sk)
        if not sr:
            lines.append(f"### `{sk}` — pending / not reached")
            lines.append("")
            continue
        lines.append(
            f"### `{sk}` — **{sr.get('outcome', '?')}** "
            f"(best score: `{sr.get('best_score', 0.0):.2f}`, snapshot: `{sr.get('best_snapshot', '-')}`)"
        )
        lines.append("")
        best_pngs = sr.get("best_pngs") or {}
        if best_pngs:
            links = " | ".join(_file_link(v, k) for k, v in best_pngs.items() if _is_valid_png(v))
            if links:
                lines.append(f"- **Best renders:** {links}")
        for it in sr.get("iterations", []):
            lines.append(
                f"- Iter {it['iteration']}: avg=`{it.get('avg_score', 0.0):.2f}` "
                f"| verdicts=`{it.get('verdicts', [])}` | tier=`{it.get('tier_used', '?')}` "
                f"| pivot=`{it.get('must_switch_tier', False)}`"
            )
            if it.get("fatal_flaws"):
                lines.append(f"  - Fatal flaws: {'; '.join(it['fatal_flaws'][:4])}")
            if it.get("concrete_fixes"):
                lines.append(f"  - Fixes requested: {'; '.join(it['concrete_fixes'][:4])}")
        lines.append("")

    if STATE["final_verify"]:
        fv = STATE["final_verify"]
        lines += ["## Final Verification", ""]
        lines.append(f"- **Compile OK:** `{fv.get('compile_ok')}` | **DocsFreshnessTests:** `{fv.get('docs_freshness_passed')}`")
        if _is_valid_png(fv.get("kit_sheet_png", "")):
            lines.append(f"- **Final kit sheet:** {_file_link(fv['kit_sheet_png'], 'final_kit_sheet.png')}")
        if fv.get("notes"):
            lines.append(f"- **Notes:** {fv['notes']}")
        lines.append("")

    if STATE["final_cohesion"]:
        fc = STATE["final_cohesion"]
        lines += ["## Final Kit Cohesion & Play Mode Checklist", ""]
        lines.append(f"- **Overall kit score:** `{fc.get('overall_score', 0.0):.2f}` | **Cohesion OK:** `{fc.get('kit_cohesion_ok')}`")
        if fc.get("strongest_skills"):
            lines.append(f"- **Strongest:** {', '.join(fc['strongest_skills'])}")
        if fc.get("remaining_polish_items"):
            lines.append("- **Remaining polish ideas:**")
            for item in fc["remaining_polish_items"]:
                lines.append(f"  - {item}")
        if fc.get("play_mode_checklist"):
            lines.append("- **Play Mode checklist for eyes:**")
            for item in fc["play_mode_checklist"]:
                lines.append(f"  - [ ] {item}")
        lines.append("")

    (OUT_DIR / "REPORT.md").write_text("\n".join(lines), encoding="utf-8")


# ── Critic Runners (Fresh Context, Zero Code Bias) ──────────────────────────

CRITIC_PROFILES = [
    (
        "Combat Readability & Framing Critic",
        "Focus ruthlessly on gameplay readability at real Fuyuki camera distance (16.64 m, FOV 60°, HDR + Bloom): "
        "primary silhouette clarity on BOTH dark Fuyuki asphalt (left) and sunlit concrete tile (right) and night mode, "
        "exact weapon/hand motion anchoring (no wrong-side arcs or floating trails), clean fade-out by +0.45 s with zero "
        "lingering noise/clutter, and controlled Bloom (no whiteout bloom soup or invisible 1px lines).",
    ),
    (
        "Art Direction & Benchmark Critic",
        "Focus ruthlessly on artistic polish and programmer-art detection: flag any rigid sticks, flat floor stickers, "
        "primitive geometric cones/donuts/rings, repetitive stacked ribbons, or messy noise meshes. Judge brushwork/asset "
        "richness directly against the side-by-side A/B benchmark in ab_benchmark.png and check strict adherence to the "
        "user's style brief and anime cohesion with Fuyuki + HeroLit.",
    ),
]


async def run_critic_panel(skill_label: str, pngs: dict, extra_context: str = "") -> list:
    valid_items = [(k, v) for k, v in pngs.items() if _is_valid_png(v)]
    if not valid_items:
        raise RuntimeError(f"No valid rendered PNGs to critique for {skill_label}: {pngs}")

    png_list_md = "\n".join(f"- `{k}`: `{v}`" for k, v in valid_items)
    profiles = CRITIC_PROFILES[:CRITICS_PER_ROUND]

    def _make_critic(profile):
        role_title, focus_text = profile
        prompt = f"""You are an independent, ruthless art director reviewing rendered Unity VFX PNGs for hero `{HERO}`, skill `{skill_label}`.
You have ZERO authoring history — judge ONLY what is actually visible in the PNG images. Do NOT inspect C# code.

## Images to inspect (MUST call `read_file` with `ImageOptions={{"MediaResolution": "high"}}` on EVERY image below)
{png_list_md}

## Target Style Brief
{STYLE_BRIEF}

## In-Game A/B Benchmark (right panel in `ab_benchmark`)
`{BENCHMARK}`

## Your Specialist Focus ({role_title})
{focus_text}
{extra_context}

## Hard Scoring Rubric (strict — do NOT inflate!)
- 9.0–10.0: Studio-grade anime combat VFX; clearly equals or beats `{BENCHMARK}` at 16.6 m in day, tile, and night.
- 8.0–8.9: Strong, readable, clean tail, zero programmer-art telltales, holds up next to `{BENCHMARK}`.
- 6.5–7.9: Usable base, but noticeable issues (contrast drop, slightly generic geometry, anchoring/timing flaw, or weaker than benchmark).
- < 6.5: Programmer-art, bloom soup, unreadable at 16.6 m, wrong silhouette, or lingering clutter.

Verdict rules:
- `"pass"`: ONLY if score >= {PASS_SCORE}, zero `fatal_flaws`, `readability_ok=true`, `no_programmer_art=true`, `anchored_and_clean_tail=true`, `holds_up_vs_benchmark=true`.
- `"switch_tier"`: if the fundamental asset/shader approach looks like programmer-art or cannot beat `{BENCHMARK}` via small parameter tweaks (recommend a concrete Tier 1 `.mdx`/`.vpcf` or Tier 2 `SkillFxLayer` brushwork pivot in `suggested_pivot`).
- `"tune"`: if the asset/silhouette choice is strong and specific concrete fixes (scale, timing, 5-stop ramp, anchor, fade tail) will push it over {PASS_SCORE}.

Return your structured judgment via `finish`."""
        return agent(
            prompt=prompt,
            schema=CRITIC_SCHEMA,
            role=f"{role_title} ({skill_label})",
            type_name="research",
            model=CRITIC_MODEL,
        )

    return await parallel(profiles, _make_critic)


def summarize_critics(critics: list) -> dict:
    scores = [float(c.get("score", 0.0)) for c in critics]
    avg_score = sum(scores) / max(1, len(scores))
    verdicts = [c.get("verdict", "tune") for c in critics]
    fatal_flaws = []
    concrete_fixes = []
    pivots = []
    for c in critics:
        role = c.get("critic_role", "Critic")
        for f in c.get("fatal_flaws") or []:
            fatal_flaws.append(f"[{role}] {f}")
        for fx in c.get("concrete_fixes") or []:
            concrete_fixes.append(f"[{role}] {fx}")
        piv = (c.get("suggested_pivot") or "").strip()
        if piv:
            pivots.append(f"[{role}] {piv}")
    all_pass = (
        len(critics) > 0
        and all(v == "pass" for v in verdicts)
        and all(
            c.get("readability_ok")
            and c.get("no_programmer_art")
            and c.get("anchored_and_clean_tail")
            and c.get("holds_up_vs_benchmark")
            for c in critics
        )
        and len(fatal_flaws) == 0
        and avg_score >= PASS_SCORE
    )
    any_switch = any(v == "switch_tier" for v in verdicts)
    return {
        "avg_score": round(avg_score, 2),
        "scores": [round(s, 2) for s in scores],
        "verdicts": verdicts,
        "all_pass": all_pass,
        "any_switch_tier": any_switch,
        "fatal_flaws": fatal_flaws,
        "concrete_fixes": concrete_fixes,
        "pivots": pivots,
    }


# ── Unity Builder Prompt Generator (Strictly Sequential Calls Only) ─────────

def make_builder_prompt(
    *,
    skill: str,
    render_dir: Path,
    visual_language: dict,
    skill_spec: dict,
    hero_scout: dict,
    assets_scout: dict,
    audit_scout: dict,
    proposal: dict = None,
    iteration: int = 1,
    prior_feedback: dict = None,
    must_switch_tier: bool = False,
) -> str:
    strip_day = (render_dir / "strip_day.png").as_posix()
    strip_night = (render_dir / "strip_night.png").as_posix()
    ab_bench = (render_dir / "ab_benchmark.png").as_posix()
    hd_peak = (render_dir / "hd_peak.png").as_posix()
    scoped_str = "\n".join(f"  - `{p}`" for p in SCOPED_PATHS)

    proposal_block = ""
    if proposal:
        proposal_block = f"""
## Assigned Concept Proposal (implement THIS distinct strategy)
{json.dumps(proposal, indent=2, ensure_ascii=False)}
"""

    feedback_block = ""
    if prior_feedback:
        pivot_banner = (
            "\n**MANDATORY TIER / ASSET PIVOT:** Previous approach stalled or was flagged as programmer-art. "
            "DO NOT just nudge shader floats! Replace the core visual asset/strategy using a stronger Tier 1 "
            "(`.mdx`/`.vpcf` via `VfxPlayer`) or Tier 2 (`SkillFxLayer` + `BladePathSet` + studio brushwork sprites) "
            "approach guided by the critic pivots below.\n"
            if must_switch_tier
            else ""
        )
        feedback_block = f"""
## Previous Iteration Critic Feedback (iteration {iteration - 1}, avg score {prior_feedback.get('avg_score', 0.0):.2f})
{pivot_banner}
- Fatal flaws: {json.dumps(prior_feedback.get('fatal_flaws', []), ensure_ascii=False)}
- Concrete fixes: {json.dumps(prior_feedback.get('concrete_fixes', []), ensure_ascii=False)}
- Suggested pivots: {json.dumps(prior_feedback.get('pivots', []), ensure_ascii=False)}
"""

    return f"""Implement and visually render combat VFX for hero `{HERO}`, skill `{skill}` (iteration {iteration}).

## Mandatory Rules (read first)
Read `.agents/skills/hero-vfx/SKILL.md`, `.agents/rules/vfx.md`, `.agents/rules/view.md`, and `.agents/rules/local-visual.md`.
- **Pre-approved unattended run:** The user has ALREADY approved autonomous execution of this workflow run — do NOT pause, do NOT ask questions, and do NOT access files outside the workspace (reuse already-imported `.mdx`/`.vpcf`/texture assets inside `Assets/` and `docs/VFX_CATALOG.md` rather than importing external Dota/WC3 archives).
- **Hard pipeline hierarchy:** Prefer Tier 1 (`VfxPlayer` with real `.mdx`/`.vpcf` assets) and Tier 2 (`SkillFxLayer` + `BladePathSet` + studio brushwork textures with calibrated 5-stop linear `SkillFxLayer.Ramp`) over procedural shapes. Reserve Tier 3 procedural shaders strictly for screen/depth post-processing (`MysticEyes.shader`), victim material shifts (`ChromaticSever.shader`), and `MapNavGrid`-draped ground zones (`BaseZoneGround.shader`).
- **NEVER** write a large procedural slash engine (`atan2`/`smoothstep` rings/cones/donuts) and **NEVER** synthesize slash/dust PNGs in Python.
- **Max 3 roles per attack beat:** (1) primary silhouette readable at 16.6 m, (2) focused impact/accent flash, (3) sparse micro-detail. Clean by +0.45 s.
- **Edit scope:** Edit ONLY inside these hero-scoped paths (do NOT touch `Fbt.Core`, other heroes, `Fuyuki.unity`, or `ProjectSettings/`):
{scoped_str}
- **NO git mutations:** NEVER call `git commit`, `git reset`, `git checkout`, or `git clean`.
- **Unity MCP safety:** NEVER call `refresh_unity`, `execute_code`, and `run_tests` in parallel in the same turn. Never enter Play Mode or start FishNet host.
  - `refresh_unity`: `{{"compile":"request","mode":"if_dirty","scope":"scripts","wait_for_ready":true}}`
  - `read_console`: `{{"action":"get","types":["error"],"count":"20","format":"plain","include_stacktrace":false}}`

## Style Brief & Visual Language
{STYLE_BRIEF}

```json
{json.dumps(visual_language, indent=2, ensure_ascii=False)}
```

## Skill Spec (`{skill}`)
```json
{json.dumps(skill_spec, indent=2, ensure_ascii=False)}
```
{proposal_block}{feedback_block}
## Context From Discovery Scouts
- Hero model & hooks: `{json.dumps(hero_scout, ensure_ascii=False)[:4500]}`
- Available catalog / Tier 1–3 assets: `{json.dumps(assets_scout, ensure_ascii=False)[:4500]}`
- Benchmark (`{BENCHMARK}`) & audit harness recipe: `{json.dumps(audit_scout, ensure_ascii=False)[:3000]}`

## Required Execution Steps (strictly sequential)
1. Implement/refine `{skill}` VFX cleanly inside the scoped paths.
2. Create or update the reusable Editor harness `{audit_scout.get('audit_harness_path') or f'Assets/Fbt/Tools/Editor/{HERO}VfxAudit.cs'}` using `VisualAuditArena` (`FrameFuyukiCam` at 16.64 m, FOV 60°, pitch 55°, HDR + URP PostProcessing/Bloom) with the real animated `{HERO}` model and an enemy dummy.
3. Call `refresh_unity` (wait_for_ready=true), then `read_console` (errors). If ANY compile error exists, fix all errors and re-run `refresh_unity` + `read_console` until 0 errors.
4. Run a SHORT 1–3 line `execute_code` call invoking your Editor harness to render ALL FOUR PNGs into `{render_dir.as_posix()}`:
   - `strip_day`: `{strip_day}` (`VisualArenaSurface.SplitAsphaltAndTile`, `nightShare: 0f`, 4-beat `CaptureStripPng`: startup `0.00 s`, peak `+0.08 s`, follow-through `+0.25 s`, tail `+0.50 s`)
   - `strip_night`: `{strip_night}` (`VisualArenaSurface.SplitAsphaltAndTile`, `nightShare: 1f`, same 4 beats)
   - `ab_benchmark`: `{ab_bench}` (`CaptureComparisonPng`: left = `{HERO}` `{skill}` peak beat, right = `{BENCHMARK}` peak beat at identical `FrameFuyukiCam`)
   - `hd_peak`: `{hd_peak}` (`CapturePng` at `960x540` of peak beat at `FrameFuyukiCam`)
5. Verify via `read_file` on at least `strip_day` and `ab_benchmark` that effects ACTUALLY rendered (not blank frames / missing VFX / broken pose). If blank or broken, fix the harness or VFX immediately before finishing.
6. Return exact results via `finish`."""


# ── Main Orchestration Pipeline ─────────────────────────────────────────────

async def run_pipeline(scope):
    start_ts = time.monotonic()
    snap = SnapshotManager(WORKSPACE, SCOPED_PATHS, SNAPSHOTS_DIR)

    # ── Phase 0: Setup & Safe Baseline Snapshot ─────────────────────────────
    phase("Phase 0: Setup & Baseline Snapshot")
    baseline = snap.save("baseline")
    restore_ps1 = snap.write_restore_ps1(OUT_DIR, "baseline")
    log(
        f"Hero={HERO} | Skills={SKILLS} (anchor={ANCHOR_SKILL}) | "
        f"Benchmark='{BENCHMARK}' | Concepts={TOURNAMENT_CONCEPTS} | "
        f"MaxIter={MAX_ITERATIONS} | PassScore={PASS_SCORE} | DryRun={DRY_RUN}"
    )
    log(f"Baseline snapshot saved ({len(baseline['files'])} files under scoped paths). Restore script: {restore_ps1}")
    write_state_and_report(time.monotonic() - start_ts, tokens_used(scope))

    # ── Phase 1: Parallel Cheap Scouts (flash, read-only) ───────────────────
    phase("Phase 1: Discovery Scouts (parallel flash)")
    extra_paths_hint = (
        f"Also inspect these extra paths if they exist: {EXTRA_CONTEXT_PATHS}."
        if EXTRA_CONTEXT_PATHS
        else ""
    )

    scout_jobs = [
        (
            "hero",
            f"Scout hero `{HERO}` for VFX design across skills `{SKILLS}`.\n"
            f"Inspect `Assets/Fbt/View/Heroes/{HERO}/`, `Assets/Fbt/View/AbilityVisuals.{HERO}.cs`, "
            f"relevant Core abilities under `Assets/Fbt/Core/`, and `docs/STATUS.md`. {extra_paths_hint}\n"
            f"Return compact structured info: FBX path, every target skill's mechanics, real animation clip names "
            f"& beat timings, weapon reach/hand anchoring, `SimEvent` / LoadoutView hook points, and existing VFX files.",
            SCOUT_HERO_SCHEMA,
            f"Hero Scout ({HERO})",
        ),
        (
            "assets",
            f"Scout existing authored VFX assets in `fbt_unity` suitable for hero `{HERO}` skills `{SKILLS}`.\n"
            f"Style brief: {STYLE_BRIEF}\n"
            f"Inspect `.agents/skills/hero-vfx/SKILL.md`, `docs/VFX_CATALOG.md`, relevant contact sheets in "
            f"`docs/vfx_catalog/` (use `read_file` on the most promising sheets), `Assets/Fbt/View/Resources/Vfx/`, "
            f"`Assets/Fbt/View/Vfx/SkillFxLayer.cs`, `Assets/Fbt/View/Vfx/BladePathSet.cs`, "
            f"and shared shaders (`ChromaticSever.shader`, `MysticEyes.shader`, `BaseZoneGround.shader`).\n"
            f"Return real verified asset paths only (no invented paths).",
            SCOUT_ASSETS_SCHEMA,
            f"VFX Asset Scout ({HERO})",
        ),
        (
            "audit",
            f"Scout the visual audit harness pattern and benchmark `{BENCHMARK}`.\n"
            f"Inspect `Assets/Fbt/Tools/Editor/VisualAuditArena.cs`, `Assets/Fbt/Tools/Editor/TrueTohnoTVisualAudit.cs`, "
            f"and the files implementing benchmark `{BENCHMARK}` (e.g. `Assets/Fbt/View/Heroes/Valencina/`).\n"
            f"Return a concise recipe for writing `Assets/Fbt/Tools/Editor/{HERO}VfxAudit.cs` that captures "
            f"`FrameFuyukiCam` day/night 4-beat strips (`CaptureStripPng`), HD peak (`CapturePng` 960x540), "
            f"and side-by-side A/B comparison (`CaptureComparisonPng`) against `{BENCHMARK}`.",
            SCOUT_AUDIT_SCHEMA,
            f"Benchmark & Audit Scout ({HERO})",
        ),
    ]

    scout_outputs = await parallel(
        scout_jobs,
        lambda job: agent(
            prompt=job[1],
            schema=job[2],
            role=job[3],
            type_name="research",
            model=SCOUT_MODEL,
        ),
    )
    hero_scout, assets_scout, audit_scout = scout_outputs
    (OUT_DIR / "scouts.json").write_text(
        json.dumps({"hero": hero_scout, "assets": assets_scout, "audit": audit_scout}, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )
    log(
        f"Scouts finished: {len(hero_scout.get('skills', []))} skills mapped, "
        f"{len(assets_scout.get('tier1_candidates', []))} Tier-1 candidates found."
    )

    # ── Phase 2: Art Director Plan (Neon / inherit, read-only) ──────────────
    phase("Phase 2: Art Direction & VFX Spec")
    art_plan = await agent(
        prompt=f"""You are the Lead VFX Art Director for `fbt_unity`.
Read `.agents/skills/hero-vfx/SKILL.md` and `.agents/rules/vfx.md`, then synthesize the discovery scouts into a concrete VFX plan for `{HERO}` across skills `{SKILLS}`.

## User Style Brief
{STYLE_BRIEF}

## A/B Benchmark
`{BENCHMARK}`

## Discovery Data
- Hero Scout: `{json.dumps(hero_scout, ensure_ascii=False)[:5500]}`
- Asset Scout: `{json.dumps(assets_scout, ensure_ascii=False)[:5500]}`

## Requirements
1. Define a unified `visual_language` (5-stop linear color ramp, dark asphalt + sunlit tile + night contrast rules, max 3 layers per beat, explicit forbidden programmer-art patterns).
2. Create `{TOURNAMENT_CONCEPTS}` genuinely DISTINCT `anchor_proposals` for anchor skill `{ANCHOR_SKILL}` (each must use a meaningfully different asset tier / composition strategy — e.g. Tier 2 `SkillFxLayer` brushwork vs Tier 1 curated `.mdx`/`.vpcf` + accent vs high-contrast anime hybrid — NOT minor color variations).
3. Create concrete `skill_specs` for EVERY skill in `{SKILLS}` grounded in real verified asset paths and exact animation beat timings.

Return the plan via `finish`.""",
        schema=ART_PLAN_SCHEMA,
        role=f"Art Director ({HERO})",
        type_name="research",
        model=AUTHOR_MODEL,
    )
    (OUT_DIR / "plan.json").write_text(json.dumps(art_plan, indent=2, ensure_ascii=False), encoding="utf-8")
    visual_language = art_plan["visual_language"]
    skill_spec_map = {s["skill"]: s for s in art_plan.get("skill_specs", [])}
    proposals = (art_plan.get("anchor_proposals") or [])[:TOURNAMENT_CONCEPTS]
    log(f"Art plan locked: {len(proposals)} anchor proposal(s), {len(skill_spec_map)} skill spec(s).")

    if DRY_RUN:
        STATE["status"] = "dry_run_complete"
        write_state_and_report(time.monotonic() - start_ts, tokens_used(scope))
        log(f"Dry run complete. Plan saved to {OUT_DIR / 'plan.json'} and {OUT_DIR / 'REPORT.md'}.")
        return

    # ── Phase 3: Optional Best-of-N Tournament on Anchor Skill ──────────────
    seeded_anchor = None
    if TOURNAMENT_CONCEPTS > 1 and len(proposals) > 1:
        phase(f"Phase 3: Anchor Tournament ({ANCHOR_SKILL}, {len(proposals)} concepts)")
        tournament_records = []
        anchor_spec = skill_spec_map.get(ANCHOR_SKILL) or {"skill": ANCHOR_SKILL}

        for idx, prop in enumerate(proposals):
            if idx > 0:
                snap.restore("baseline")
            concept_dir = RENDERS_DIR / f"tournament_{_sanitize_slug(ANCHOR_SKILL)}_c{idx}"
            concept_dir.mkdir(parents=True, exist_ok=True)
            log(f"Building tournament concept #{idx}: {prop['name']} ({prop['primary_tier']})")

            try:
                build_res = await agent(
                    prompt=make_builder_prompt(
                        skill=ANCHOR_SKILL,
                        render_dir=concept_dir,
                        visual_language=visual_language,
                        skill_spec=anchor_spec,
                        hero_scout=hero_scout,
                        assets_scout=assets_scout,
                        audit_scout=audit_scout,
                        proposal=prop,
                        iteration=1,
                    ),
                    schema=BUILD_RESULT_SCHEMA,
                    role=f"Concept #{idx} Builder ({ANCHOR_SKILL})",
                    type_name="self",
                    model=AUTHOR_MODEL,
                )
            except BudgetExceeded:
                raise
            except Exception as exc:
                log(f"[WARN] Concept #{idx} build failed: {exc}")
                tournament_records.append({
                    "index": idx, "name": prop["name"], "compile_ok": False,
                    "avg_score": 0.0, "error": str(exc), "pngs": {},
                })
                continue

            snap_name = f"tournament_c{idx}"
            snap.save(snap_name)

            pngs = build_res.get("pngs") or {}
            valid_pngs = {k: v for k, v in pngs.items() if _is_valid_png(v)}
            if not build_res.get("compile_ok") or not valid_pngs:
                log(f"[WARN] Concept #{idx} did not produce valid compile/PNGs.")
                tournament_records.append({
                    "index": idx, "name": prop["name"], "compile_ok": False,
                    "tier_used": build_res.get("tier_used", prop["primary_tier"]),
                    "avg_score": 0.0, "pngs": pngs, "snapshot": snap_name,
                })
                continue

            critics = await run_critic_panel(
                f"{ANCHOR_SKILL} concept #{idx} ({prop['name']})",
                valid_pngs,
                extra_context=f"Concept approach: {prop['primary_tier']} — {prop['composition_plan']}",
            )
            csum = summarize_critics(critics)
            log(f"Concept #{idx} ({prop['name']}) scored avg={csum['avg_score']} verdicts={csum['verdicts']}")
            tournament_records.append({
                "index": idx,
                "name": prop["name"],
                "compile_ok": True,
                "tier_used": build_res.get("tier_used", prop["primary_tier"]),
                "pngs": valid_pngs,
                "snapshot": snap_name,
                "critic_summary": csum,
                "avg_score": csum["avg_score"],
            })

        valid_concepts = [c for c in tournament_records if c.get("compile_ok") and c.get("pngs")]
        if not valid_concepts:
            snap.restore("baseline")
            log("[WARN] No tournament concept succeeded; restored baseline and continuing to polish loop.")
        elif len(valid_concepts) == 1:
            winner = valid_concepts[0]
            snap.restore(winner["snapshot"])
            STATE["tournament"] = {
                "winner_index": winner["index"],
                "winner_name": winner["name"],
                "rationale": "Only valid rendered concept.",
                "concepts": tournament_records,
            }
            seeded_anchor = winner
            log(f"Tournament winner (sole valid): Concept #{winner['index']} ({winner['name']})")
        else:
            compare_lines = []
            for c in valid_concepts:
                compare_lines.append(
                    f"### Concept #{c['index']} — {c['name']} (`{c['tier_used']}`, critic avg {c['avg_score']:.2f})\n"
                    + "\n".join(f"- `{k}`: `{v}`" for k, v in c["pngs"].items())
                )
            judge = await agent(
                prompt=f"""You are the Head Art Director judging a visual tournament for `{HERO}` skill `{ANCHOR_SKILL}`.
Inspect EVERY PNG from ALL concepts below via `read_file` with `ImageOptions={{"MediaResolution": "high"}}`, and pick the single strongest visual foundation to carry forward for the entire hero kit.

## Style Brief
{STYLE_BRIEF}

## Benchmark
`{BENCHMARK}`

## Candidate Concepts
{chr(10).join(compare_lines)}

Pick the concept with the best silhouette readability at 16.6 m, cleanest brushwork/asset craft (zero programmer-art), and strongest match to `{BENCHMARK}` and the style brief. Return via `finish`.""",
                schema=JUDGE_SCHEMA,
                role=f"Tournament Judge ({ANCHOR_SKILL})",
                type_name="research",
                model=CRITIC_MODEL,
            )
            valid_by_idx = {c["index"]: c for c in valid_concepts}
            win_idx = judge.get("winner_index")
            winner = valid_by_idx.get(win_idx) or max(valid_concepts, key=lambda c: c["avg_score"])
            snap.restore(winner["snapshot"])
            if judge.get("carryover_fixes"):
                winner["critic_summary"]["concrete_fixes"] = (
                    list(judge["carryover_fixes"]) + list(winner["critic_summary"].get("concrete_fixes", []))
                )
            STATE["tournament"] = {
                "winner_index": winner["index"],
                "winner_name": winner["name"],
                "rationale": judge.get("rationale", ""),
                "rankings": judge.get("rankings", []),
                "concepts": tournament_records,
            }
            seeded_anchor = winner
            log(f"Tournament winner: Concept #{winner['index']} ({winner['name']}) — {judge.get('rationale', '')}")

        write_state_and_report(time.monotonic() - start_ts, tokens_used(scope))

    # ── Phase 4: Iterative Polish Loop (Strictly Sequential per Skill) ──────
    # Order anchor skill first so approved visual language propagates to remaining skills.
    ordered_skills = [ANCHOR_SKILL] + [s for s in SKILLS if s != ANCHOR_SKILL]

    for skill in ordered_skills:
        phase(f"Phase 4: Polish Skill '{skill}'")
        skill_spec = skill_spec_map.get(skill) or {"skill": skill}
        skill_slug = _sanitize_slug(skill)

        best_score = -1.0
        best_snapshot = None
        best_pngs = {}
        prior_feedback = None
        stagnant_rounds = 0
        must_switch_tier = False
        iter_log = []
        outcome = "in_progress"

        if skill == ANCHOR_SKILL and seeded_anchor is not None:
            csum = seeded_anchor["critic_summary"]
            best_score = csum["avg_score"]
            best_snapshot = seeded_anchor["snapshot"]
            best_pngs = seeded_anchor["pngs"]
            prior_feedback = csum
            must_switch_tier = bool(csum["any_switch_tier"])
            iter_log.append({
                "iteration": 0,
                "avg_score": csum["avg_score"],
                "verdicts": csum["verdicts"],
                "tier_used": seeded_anchor.get("tier_used", "?"),
                "must_switch_tier": False,
                "fatal_flaws": csum["fatal_flaws"],
                "concrete_fixes": csum["concrete_fixes"],
                "pngs": best_pngs,
                "snapshot": best_snapshot,
            })
            if csum["all_pass"]:
                outcome = "passed_in_tournament"
                log(f"Skill '{skill}' already passed in tournament (avg={best_score:.2f}).")

        if outcome == "in_progress":
            # Save pre-skill checkpoint so a broken skill cannot corrupt earlier finished skills.
            pre_skill_snap = f"pre_skill_{skill_slug}"
            snap.save(pre_skill_snap)
            if best_snapshot is None:
                best_snapshot = pre_skill_snap

            for it in range(1, MAX_ITERATIONS + 1):
                iter_dir = RENDERS_DIR / skill_slug / f"iter_{it}"
                iter_dir.mkdir(parents=True, exist_ok=True)
                log(f"[{skill}] Iteration {it}/{MAX_ITERATIONS} (best={best_score:.2f}, pivot={must_switch_tier})")

                try:
                    build_res = await agent(
                        prompt=make_builder_prompt(
                            skill=skill,
                            render_dir=iter_dir,
                            visual_language=visual_language,
                            skill_spec=skill_spec,
                            hero_scout=hero_scout,
                            assets_scout=assets_scout,
                            audit_scout=audit_scout,
                            iteration=it,
                            prior_feedback=prior_feedback,
                            must_switch_tier=must_switch_tier,
                        ),
                        schema=BUILD_RESULT_SCHEMA,
                        role=f"VFX Author ({skill} iter {it})",
                        type_name="self",
                        model=AUTHOR_MODEL,
                    )
                except BudgetExceeded:
                    if best_snapshot:
                        snap.restore(best_snapshot)
                    raise
                except Exception as exc:
                    log(f"[WARN] [{skill}] iter {it} author failed: {exc}")
                    iter_log.append({"iteration": it, "avg_score": 0.0, "error": str(exc)})
                    stagnant_rounds += 1
                    continue

                snap_name = f"skill_{skill_slug}_iter_{it}"
                snap.save(snap_name)

                pngs = build_res.get("pngs") or {}
                valid_pngs = {k: v for k, v in pngs.items() if _is_valid_png(v)}
                if not build_res.get("compile_ok") or not valid_pngs:
                    log(f"[WARN] [{skill}] iter {it} failed compile or produced no valid PNGs.")
                    iter_log.append({
                        "iteration": it,
                        "avg_score": 0.0,
                        "verdicts": ["compile_or_render_fail"],
                        "tier_used": build_res.get("tier_used", "?"),
                        "fatal_flaws": build_res.get("console_errors") or ["Missing or invalid rendered PNGs"],
                    })
                    stagnant_rounds += 1
                    continue

                try:
                    critics = await run_critic_panel(f"{skill} iter {it}", valid_pngs)
                except BudgetExceeded:
                    if best_snapshot:
                        snap.restore(best_snapshot)
                    raise
                except Exception as exc:
                    log(f"[WARN] [{skill}] iter {it} critic failed: {exc}")
                    continue

                csum = summarize_critics(critics)
                prev_best = best_score
                improved = csum["avg_score"] > best_score
                meaningful_gain = (csum["avg_score"] - max(0.0, prev_best)) >= STALL_THRESHOLD

                if improved:
                    best_score = csum["avg_score"]
                    best_snapshot = snap_name
                    best_pngs = valid_pngs
                    stagnant_rounds = 0 if meaningful_gain else (stagnant_rounds + 1)
                else:
                    stagnant_rounds += 1
                    if prev_best > 0 and csum["avg_score"] < prev_best - 0.5:
                        log(
                            f"[{skill}] Regression ({csum['avg_score']:.2f} < {prev_best:.2f}); "
                            f"restoring '{best_snapshot}' before next round."
                        )
                        snap.restore(best_snapshot)

                iter_log.append({
                    "iteration": it,
                    "avg_score": csum["avg_score"],
                    "scores": csum["scores"],
                    "verdicts": csum["verdicts"],
                    "tier_used": build_res.get("tier_used", "?"),
                    "assets_used": build_res.get("assets_used", []),
                    "must_switch_tier": must_switch_tier,
                    "fatal_flaws": csum["fatal_flaws"],
                    "concrete_fixes": csum["concrete_fixes"],
                    "pngs": valid_pngs,
                    "snapshot": snap_name,
                })
                log(
                    f"[{skill}] iter {it}: avg={csum['avg_score']:.2f} "
                    f"(best={best_score:.2f}) verdicts={csum['verdicts']}"
                )

                prior_feedback = csum
                must_switch_tier = bool(csum["any_switch_tier"] or stagnant_rounds >= 2)

                STATE["skill_results"][skill] = {
                    "outcome": "in_progress",
                    "best_score": best_score,
                    "best_snapshot": best_snapshot,
                    "best_pngs": best_pngs,
                    "iterations": iter_log,
                }
                write_state_and_report(time.monotonic() - start_ts, tokens_used(scope))

                if csum["all_pass"]:
                    outcome = "passed"
                    log(f"[{skill}] PASSED at iter {it} (avg={csum['avg_score']:.2f}).")
                    break

            if outcome == "in_progress":
                outcome = "max_iterations_best_kept"
                if best_snapshot:
                    snap.restore(best_snapshot)
                    log(f"[{skill}] Reached max iterations; ensured best snapshot '{best_snapshot}' ({best_score:.2f}) is active.")

        STATE["skill_results"][skill] = {
            "outcome": outcome,
            "best_score": best_score,
            "best_snapshot": best_snapshot,
            "best_pngs": best_pngs,
            "iterations": iter_log,
        }
        write_state_and_report(time.monotonic() - start_ts, tokens_used(scope))

    # ── Phase 5: Final Compile Sync, Kit Contact Sheet & Cohesion Critic ────
    if RUN_FINAL_COHESION:
        phase("Phase 5: Final Verification & Kit Cohesion Audit")
        final_sheet = (RENDERS_DIR / "final_kit_sheet.png").as_posix()
        fv = await agent(
            prompt=f"""Run final verification for `{HERO}` VFX across skills `{SKILLS}`.
1. Call `refresh_unity` (`wait_for_ready: true`), then `read_console` (`types: ["error"]`). Fix any compile error inside `{SCOPED_PATHS}` until 0 errors.
2. Call `execute_code` using `{audit_scout.get('audit_harness_path') or f'Assets/Fbt/Tools/Editor/{HERO}VfxAudit.cs'}` to render ONE combined contact sheet PNG at `{final_sheet}` showing peak beats of all polished skills `{SKILLS}` at `VisualAuditArena.FrameFuyukiCam` (16.64 m, FOV 60°, Bloom, `SplitAsphaltAndTile`).
3. Run `DocsFreshnessTests` via `run_tests` (`mode: "EditMode"`, `group_names: ["DocsFreshnessTests"]`) -> `get_test_job` (NEVER in parallel with `refresh_unity` or `execute_code`).
4. Return results via `finish`.""",
            schema=FINAL_VERIFY_SCHEMA,
            role=f"Final Verifier ({HERO})",
            type_name="self",
            model=AUTHOR_MODEL,
        )
        STATE["final_verify"] = fv

        if _is_valid_png(fv.get("kit_sheet_png", "")):
            fc = await agent(
                prompt=f"""You are the Lead Art Director performing a final cross-skill cohesion review for hero `{HERO}` (`{SKILLS}`).
Inspect `{fv['kit_sheet_png']}` via `read_file` with `ImageOptions={{"MediaResolution": "high"}}`.
Style brief: {STYLE_BRIEF}
Benchmark: `{BENCHMARK}`

Evaluate:
- Consistent palette & brushwork language across all skills
- Clear visual hierarchy (basic attacks < Q/W/E < ultimate R)
- Clean silhouette readability at 16.6 m on both asphalt and tile
- Concrete 3–6 item Play Mode feel checklist for the human reviewer (in Russian if style brief is in Russian, otherwise concise English).

Return via `finish`.""",
                schema=FINAL_COHESION_SCHEMA,
                role=f"Final Kit Cohesion Critic ({HERO})",
                type_name="research",
                model=CRITIC_MODEL,
            )
            STATE["final_cohesion"] = fc

    STATE["status"] = "completed"
    toks = tokens_used(scope)
    write_state_and_report(time.monotonic() - start_ts, toks)
    log(
        f"Workflow completed in {(time.monotonic() - start_ts) / 60.0:.1f} min. "
        f"Tokens: {toks.get('total_tokens', 0):,}. Report: {OUT_DIR / 'REPORT.md'}"
    )


# ── Entrypoint with Budget Guard ────────────────────────────────────────────

_budget_kwargs = {"max_seconds": MAX_SECONDS, "max_agents": MAX_AGENTS}
if MAX_TOKENS is not None:
    _budget_kwargs["max_tokens"] = MAX_TOKENS

_t0 = time.monotonic()
try:
    await with_budget(run_pipeline, **_budget_kwargs)
except BudgetExceeded as _be:
    STATE["status"] = f"stopped_by_budget: {_be}"
    write_state_and_report(time.monotonic() - _t0, tokens_used())
    log(f"Budget reached ({_be}). Partial best results & report saved to {OUT_DIR / 'REPORT.md'}")

print(f"REPORT: {OUT_DIR / 'REPORT.md'}")
print(f"STATE:  {OUT_DIR / 'state.json'}")
