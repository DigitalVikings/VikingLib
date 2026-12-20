using System.Linq;
using VikingLib.UI.Tooltip.Model;

namespace TooltipPreviewer
{
    public interface INamedPreviewContributor : ITooltipContributor
    {
        string Id { get; }
        string DisplayName { get; }
    }

    /// <summary>
    /// Simulates VikingWeapons enriching weapon/shield tooltips using the real shared WeaponFamilyProfiles.
    /// </summary>
    public sealed class VikingWeaponsContributor : TooltipContributorBase<TooltipItemSubject>, INamedPreviewContributor
    {
        public string Id => "VikingWeapons";
        public string DisplayName => "VikingWeapons";
        public override int Priority => 50;

        public override bool CanContribute(ITooltipContext context) =>
            base.CanContribute(context) &&
            context.TryGetSubject<TooltipItemSubject>(out var subj) &&
            subj?.Prefab.Category is PrefabCategory.Sword1H or PrefabCategory.Knife or PrefabCategory.Battleaxe2H or PrefabCategory.TowerShield;

        protected override void Contribute(TooltipDocument document, TooltipItemSubject subject, ITooltipContext context)
        {
            var familyId = subject.Prefab.Category switch
            {
                PrefabCategory.Sword1H => "sword_1h",
                PrefabCategory.Knife => "knife_1h",
                PrefabCategory.Battleaxe2H => "battleaxe_2h",
                _ => string.Empty
            };

            var passive = VikingWeapons.Families.WeaponFamilyProfiles.TryGetPassiveCallout(
                familyId,
                VikingWeapons.Families.WeaponFamilyTuning.CreateDefaults());
            if (passive.HasValue)
            {
                if (!string.IsNullOrWhiteSpace(passive.Value.TargetAttack))
                {
                    document.AddAttackEffect(
                        targetAttackTitle: passive.Value.TargetAttack!,
                        title: passive.Value.Title,
                        body: passive.Value.Body,
                        iconId: "keystone");
                }
                else
                {
                    document.AddCallout(
                        title: passive.Value.Title,
                        body: passive.Value.Body,
                        tag: null,
                        tone: TooltipTone.Accent,
                        visibility: TooltipVisibility.Always,
                        order: 310,
                        id: "contrib-viking-weapons",
                        iconId: "keystone");
                }
            }
        }
    }

    /// <summary>
    /// Simulates VikingNutrition enriching food tooltips with a Nourishing signature stat.
    /// </summary>
    public sealed class VikingNutritionContributor : TooltipContributorBase<TooltipItemSubject>, INamedPreviewContributor
    {
        public string Id => "VikingNutrition";
        public string DisplayName => "VikingNutrition";
        public override int Priority => 100;

        public override bool CanContribute(ITooltipContext context) =>
            base.CanContribute(context) &&
            context.TryGetSubject<TooltipItemSubject>(out var subj) &&
            subj?.Prefab.Category == PrefabCategory.Food;

        protected override void Contribute(TooltipDocument document, TooltipItemSubject subject, ITooltipContext context)
        {
            var foodProfile = VikingNutrition.Data.FoodCatalogData.TryGetCuratedProfile(subject.Prefab.PrefabId);
            if (foodProfile == null || !foodProfile.SignatureStat.HasValue || System.MathF.Abs(foodProfile.SignatureValue) <= 0.0001f)
                return;

            var coreStats = document.Blocks.OfType<MetricGridBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.CoreStatsBlockId);
            coreStats?.Metrics.Add(new TooltipMetric(
                label: VikingNutrition.Data.FoodCatalogData.GetStatDisplayName(foodProfile.SignatureStat.Value),
                value: VikingNutrition.Data.FoodCatalogData.FormatStatValueOnly(foodProfile.SignatureStat.Value, foodProfile.SignatureValue),
                subText: null,
                tone: TooltipTone.Accent,
                meter01: null,
                iconId: "nutrition",
                order: 40,
                inlineBadge: "Nourishing",
                inlineBadgeIconId: "nutrition"));
        }
    }

    /// <summary>
    /// Simulates VikingClimate enriching armor tooltips with Thermal Insulation metrics inline.
    /// </summary>
    public sealed class VikingClimateContributor : TooltipContributorBase<TooltipItemSubject>, INamedPreviewContributor
    {
        public string Id => "VikingClimate";
        public string DisplayName => "VikingClimate";
        public override int Priority => 110;

        public override bool CanContribute(ITooltipContext context) =>
            base.CanContribute(context) &&
            context.TryGetSubject<TooltipItemSubject>(out var subj) &&
            subj?.Prefab.Category == PrefabCategory.Armor;

        protected override void Contribute(TooltipDocument document, TooltipItemSubject subject, ITooltipContext context)
        {
            float insul = VikingClimate.Features.Temperature.GearInsulationDatabase.GetInsulation(
                subject.Prefab.PrefabId,
                subject.Prefab.DisplayName,
                subject.Prefab.DisplayName,
                VikingClimate.Features.Temperature.InsulationSlot.Chest,
                hasFrostResistance: false);
            int insulPct = (int)System.MathF.Round(insul * 100f);
            if (insulPct <= 0) return;

            var tagRow = document.Blocks.OfType<TagRowBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.TagsBlockId);
            var pill = new TooltipTag($"+{insulPct}%", TooltipTone.Neutral, "insulation");
            if (tagRow != null)
            {
                tagRow.Tags.Add(pill);
            }
            else
            {
                document.AddTagRow(new[] { pill }, TooltipVisibility.Always, order: 10, id: TooltipDocumentBuilder.TagsBlockId);
            }
        }
    }

    /// <summary>
    /// Enriches weapon and shield tooltips using the real shared VikingSkills <c>SkillTooltipMetadata</c>.
    /// </summary>
    public sealed class VikingSkillsContributor : TooltipContributorBase<TooltipItemSubject>, INamedPreviewContributor
    {
        public string Id => "VikingSkills";
        public string DisplayName => "VikingSkills";
        public override int Priority => 120;

        public override bool CanContribute(ITooltipContext context)
        {
            if (!base.CanContribute(context) || !context.TryGetSubject<TooltipItemSubject>(out var subj) || subj == null)
                return false;

            return MapCategoryToSkillType(subj.Prefab.Category) > 0;
        }

        protected override void Contribute(TooltipDocument document, TooltipItemSubject subject, ITooltipContext context)
        {
            int skillId = MapCategoryToSkillType(subject.Prefab.Category);
            if (skillId <= 0) return;

            var keystones = VikingSkills.Keystones.SkillTooltipMetadata.GetForSkill(skillId);
            int order = 320;
            for (int i = 0; i < keystones.Count; i++)
            {
                var ks = keystones[i];
                if (!string.IsNullOrWhiteSpace(ks.TargetAttackTitle))
                {
                    document.AddAttackEffect(ks.TargetAttackTitle!, ks.Name, ks.Description, iconId: "keystone");
                }
                else
                {
                    document.AddCallout(
                        title: ks.Name,
                        body: ks.Description,
                        tag: null,
                        tone: TooltipTone.Accent,
                        visibility: TooltipVisibility.Always,
                        order: order++,
                        id: $"contrib-viking-skills-{ks.KeystoneId}",
                        iconId: "keystone");
                }
            }
        }

        private static int MapCategoryToSkillType(PrefabCategory cat) => cat switch
        {
            PrefabCategory.Sword1H => 1,
            PrefabCategory.Knife => 2,
            PrefabCategory.TowerShield => 6,
            PrefabCategory.Bow => 8,
            _ => 0
        };
    }
}
