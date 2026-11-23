namespace VikingLib.Stats
{
    /// <summary>
    /// Non-destructive hook allowing downstream mods (e.g. VikingNutrition) to modify
    /// the effective base health, stamina, eitr, and health regen values of any food item
    /// without ever mutating <see cref="ItemDrop.ItemData.m_shared"/>.
    /// </summary>
    public interface IFoodBaseModifier
    {
        /// <summary>
        /// Adjusts the effective base food stats for the given item.
        /// Invoked in registration priority order starting from the item's vanilla
        /// <c>m_shared</c> values. Implementations must never mutate <paramref name="item"/>
        /// or <c>item.m_shared</c>.
        /// </summary>
        void ModifyFoodBase(ItemDrop.ItemData item, ref float health, ref float stamina, ref float eitr, ref float regen);
    }
}
