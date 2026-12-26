---
name: codex-and-patchnotes
description: >-
  Rolling pre-release Patch Notes workflow (PatchNotesPanel.LatestPatchReleased)
  and structured Russian UI copywriting rules (DescriptionBlocks, Codex, ability,
  talent, item, and buff tooltips). Use whenever gameplay mechanics or balance
  change, or when writing/editing ability, talent, item, or Codex descriptions.
---

# Patch Notes, Codex & Structured Russian Copy

## 1. Rolling Pre-Release Patch Notes (`PatchNotesPanel.cs`)
For any balance or gameplay-mechanics change (heroes, talents, masters, items, rounds, economy):
1. Check `PatchNotesPanel.LatestPatchReleased` in `PatchNotesPanel.cs` (`Tools/Launcher/publish-release.ps1` sets it to `true` on release):
   - If `true`: archive `PatchNotesPanel.BuildLatestVersion` into `PatchNotesPanel.Archive.cs`, open `+0.0.1` (today's date) in `PatchNotesPanel.BuildLatestVersion`, and reset `PatchNotesPanel.LatestPatchReleased` to `false`.
   - If `false`: append/update `PatchNotesPanel.BuildLatestVersion` (`PatchNotesPanel.Versions` `[0]`, which drives Codex `"НОВОЕ"` badges) in place without bumping the version unless asked.
2. Keep Codex and tooltip descriptors synchronized: `AbilityVisual`, `TalentVisual`, `ItemVisual`, `CodexCatalog`.

## 2. Structured Descriptions (`DescriptionBlocks`)
Reference implementations: `AbilityVisuals.TohnoShiki.cs`, `TalentVisuals.TohnoShiki.cs`, `AbilityVisuals.LiShuwen.cs`.

- Build ability, talent, item, and complex buff descriptions via `DescriptionBlocks.Create` (rendered uniformly in `432px` HUD tooltips, `KitInspectorView`, and `TalentTreePanel` with string-cached rebuilds and inline `\n` encoding; legacy plain strings fall back to `Label`).
- Layout order:
  1. `.AbilityIcon` chips.
  2. `.Summary` — 1–2 crisp, combat-scannable sentences without repeating header LVL / damage-kind / cast / CD pills. Split active and passive parts into two `.Summary` blocks prefixed with `Активно:` / `Пассивно:`.
  3. `.Stat` rows — 1 fact = 1 short row using `DescriptionBlocks.Damage`, `DescriptionBlocks.DamageRange`, `DescriptionBlocks.Sec`, `DescriptionBlocks.Num`, `DescriptionBlocks.Ctrl`, `DescriptionBlocks.Guard`. Omit internal physics trivia (offsets, step intervals, heights).
  4. `.Note` — brief caveats only (never repeat `TalentTreePanel` header `TalentCatalog.AutoUnlockReason`).
  5. `.Recast` / `.RecastPoints` — blue card inside primary skills with recasts/follow-ups pulling live stats.
  6. `.Section` / `.Talent` / `.TalentPoints` — bullet cards for stance/control rules or talent effects. Never duplicate the same facts across `.Summary`, `.Stat`, and `.TalentPoints`.

## 3. Strict Russian Copy & Glossary
- Write natural, crisp Russian: avoid stiff legalese, gaming slang, and raw anglicisms.
- Preferred terms: `оглушение`, `отбрасывание`, `удар`, `отскок назад`, `применение способностей`, `по площади` — **never** «тычка», «стан», «отброс», «бекдеш», «скиллы», «прожектайлы», «таргетные», «AoE», or raw unit `u`.
- Keep one consistent glossary: `здоровье` (never «HP»/«ОЗ»/«ХП»), `перезарядка` (never «КД» inside prose).
- State exact area geometry and pull live KV rates rather than hardcoding stale numbers.
