# Changelog

All notable changes to **VikingLib** will be documented in this file.

## [0.5.0] - 2026-12-20

### Added
- **Visual Item Dossiers & Landscape Crafting Panel**: Redesigned item tooltips and crafting/upgrade tabs with wood-and-bronze frames, attack reach/arc radars, elemental damage bars, food stat bars, and thrown bomb AoE details.
- **Unified Valheim 1.0 Item Genealogy**: Rebuilt all 910 Valheim 1.0 items into a unified class-based database so combat math and tooltips always stay in sync across weapons, shields, armor, trinkets, consumables, and ammo.
- **Stamina Regeneration Modes**: Added configurable `Vanilla`, `Flat`, `Always On`, and `Custom` stamina regeneration presets with tunable base rate, low-stamina bonus, and recovery delay.
- **Shared Configuration & UI Infrastructure**: Added unified configuration helpers, lossless config migration, and shared tooltip/icon/comfort hooks for DigitalVikings mods.

### Changed
- **Two-Digit Config Section Layout**: Standardized configuration sections to a clean two-digit numbered layout with automatic migration from legacy section names.
- **Jotunn Dependency Alignment**: Aligned mod metadata and initialization to require Jotunn as a hard dependency.

### Fixed
- **Armor & Equipment Efficiency Display**: Fixed armor, durability, and cart weight efficiency stats showing `-100%` in the VikingHub Character Stats breakdown.
- **Tooltip Clarity & Accuracy**: Prevented stagger multipliers from appearing on non-blunt attacks, fixed vanilla cleave fidelity on swords and axes, and eliminated missing-font/ellipsis log warnings.

## [0.4.0] - 2026-11-23

### Added
- **Unified VikingHub Interface**: Introduced the centralized VikingHub window with a live **Stats** tab, category filtering, and shared visual theming for DigitalVikings mods.
- **Modular Food Modifier Pipeline**: Added a clean food stat adjustment system enabling compatible mods to modify meal Health, Stamina, Eitr, and duration values safely.
- **Combat Damage Telemetry**: Added structured per-phase damage tracing to help diagnose combat modifiers and mitigation calculations.

### Changed
- **Configuration & Glossary Polish**: Refined configuration descriptions, character stat glossary formatting, and Project Auga UI/tooltip integration.

### Fixed
- **Weapon Tooltips & Attack Profiles**: Improved item tooltip rendering and secondary attack profile discovery.

## [0.3.0] - 2026-11-03

### Added
- **Dynamic Poise Scaling**: Enemy stagger thresholds now scale dynamically via a square-root health formula with customizable coefficient and outlier offsets.
- **Multi-Secondary Attack Support**: Weapon attack discovery now recognizes chained secondary attacks, rendering individual attack profiles in item dossiers.
- **Elemental Armor Absorption**: Configurable armor absorption for elemental and magic damage sources alongside physical damage mitigation.
- **Decoupled Bare-Hand Combat**: Unarmed strikes and crafted fist/claw weapons now maintain distinct secondary attack profiles and progression.

### Changed
- **Bleed Damage Model**: Bleeding afflictions now support severity-gated refresh models and dual absolute/relative health caps.
- **Combat Balance Defaults**: Retuned baseline stagger coefficient, poise linger duration, pierce precision, and shield poise retaliation.

### Fixed
- **Unspawned Creature Dossiers**: Resolved null reference exceptions when inspecting uninstantiated creature prefabs in the bestiary compendium.

## [0.2.3] - 2026-10-29

### Added
- **Creature Cleave System**: Introduced multi-target cleave scaling on creatures, granting full cleave capability to bosses and giants.
- **Status Effect Persistence**: Active Forsaken powers, meads, and potions are now preserved across logout and reconnection.
- **Combat Wounded State**: Taking direct physical damage temporarily reduces health regeneration to 33% for 8 seconds with custom HUD indicators.
- **Project Auga UI Integration**: Real-time combat and survival stats injected natively into Auga's Player panel with custom scroll drawer and quick-jump link.
- **Creature & Lore Dossiers**: Unlocked creature combat dossiers and martial treatises integrated into Hugin's Compendium and Auga's Bestiary.

### Changed
- **Modularized Phase Handlers**: Decoupled default combat phase implementations into dedicated handler structures for improved maintainability.
- **Skill Lifecycle Architecture**: Reorganized native skill interception patches into dedicated domain modules.

### Fixed
- **Eikthyr Stamina Scaling**: Corrected Forsaken power stamina cost calculation to grant the full intended 60% discount.

## [0.2.2] - 2026-10-27

### Changed
- **Calibrated Stagger Durations**: Refined stagger recovery windows across creature tiers (Minor foes ~2.0s, Standard mobs ~2.75s, Heavy elites ~4.0s, Bosses full 5.0s, and Player 2.0s baseline).
- **Combat Dossier Formatting**: Streamlined weapon tooltip layout, attack profile headers, and keybinding prompt clarity.

## [0.2.1] - 2026-10-25
### Fixed
- Fixed critical game startup error triggered by cooking station drop yield telemetry registration.

## [0.2.0] - 2026-10-25

### Added
- **Universal Poise & Boss Stagger Engine**: Continuous poise accumulation, uniform stagger duration, and overhead stagger meters, enabling full stagger stuns against all world bosses and giants.
- **Economic Yield Engine**: Configurable gathering, mining, woodcutting, cooking, and crafting bonus yield mechanics with detailed logging receipts.
- **Physical Triad Calibration**: Scaled Slash Bleed to 35% of post-mitigation damage, Melee Pierce Precision to +25%, and decoupled enemy physical attack stagger buildup.

### Changed
- Default cleave mode changed from `Continuous` to `Geometric`.

## [0.1.0] - 2026-10-25

### Added
- **6-Phase Combat Pipeline**: Modular damage processing framework (`PreCheck`, `AttackerModifiers`, `TargetDefenses`, `Mitigation`, `Execution`, `PostHitProcs`) supporting multi-target cleave, armor penetration, and continuous resistances.
- **Universal Poise & Boss Stagger Engine**: Continuous poise accumulation, uniform stagger duration, and overhead stagger meters, enabling full stagger stuns against all world bosses and giants.
- **Dual-Space 3-Tier Stat Architecture**: Standardized mathematical engine evaluating character stats across 90+ tokens using flat bases, additive percentages, and compounding multipliers with asymptotic stamina efficiencies.
- **Multi-Slice Status Effect System**: Dynamic status effect architecture supporting severity-gated bleed refresh, DPS rate bounds, duration-first absorption shields, and automated stat scaling.
- **Economic Yield & Environmental Engine**: Configurable gathering, mining, and woodcutting drop scaling, plus detection utilities for felled logs.
- **Network Serialization Protocol**: Robust binary protocol maintaining byte symmetry and save-file safety for custom combat data over RPCs.
