using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 界面文案单点——类型面板与后续区域共用的中文名，避免同一类别在多处各写一份。
    /// 只承载「数据面的枚举 → 人能读的字」，不承载布局与样式。
    /// </summary>
    public static class EDG_Text
    {
        /// <summary>
        /// 取类别中文名——七类互斥且穷尽（口径 → docs/entity-set.md §一）。
        /// </summary>
        /// <param name="category">实体类别。</param>
        /// <returns>中文名。</returns>
        public static string Get_Category_Name(Entity_Category category)
        {
            if (category == Entity_Category.Deco)
            {
                return "装饰物";
            }
            if (category == Entity_Category.Breakable)
            {
                return "可破坏物";
            }
            if (category == Entity_Category.Pawn)
            {
                return "可控单位";
            }
            if (category == Entity_Category.Projectile)
            {
                return "投射物";
            }
            if (category == Entity_Category.Item)
            {
                return "物品";
            }
            if (category == Entity_Category.Skill)
            {
                return "技能";
            }
            return "增益";
        }
    }
}
