# VikingLib Roadmap

Planned future passes and architectural work for **VikingLib** (by DigitalVikings).

## Planned: Non-Damaging Staffs & Utility Bombs Tooltip Pass
Dedicated tooltip enrichment pass for non-damaging magic staffs and utility/AoE thrown bombs once a broader magic or alchemy overhaul is scheduled:

- **Summoning & Support Staffs (`StaffShield`, `StaffSkeleton`, `StaffRedTroll`, `StaffSpiritCaller`):** Surface structured spell metrics (e.g. shield bubble HP, summon cap & level scaling, Eitr/Blood HP cost breakdown) beyond the current concise spell description.
- **Utility & AoE Bombs (`BombSmoke`, `BombLava`, `BombDynamite`, `BombBile`, `BombOoze`, `BombBlob_*`):** Surface AoE radius, cloud duration, DoT tick rates, and status effects cleanly under `ThrownWeaponArchetype`.
