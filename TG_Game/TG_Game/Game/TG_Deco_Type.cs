namespace TG_Game
{
    /// <summary>
    /// 装饰物类型——纯外观形体参数：占位半径 / 高度 / 颜色号，外加留位的资产键。
    /// 资产键第一期不参与渲染（占位圆柱代替），接真资产时外观层按它换模型。
    /// </summary>
    public sealed class TG_Deco_Type
    {
        /// <summary>
        /// 构造装饰物类型。
        /// </summary>
        /// <param name="type_id">类型编号（1 起连续）。</param>
        /// <param name="key">类型键（下划线分段）。</param>
        /// <param name="asset_key">资产键——第一期留位，可为空串。</param>
        /// <param name="radius">占位半径（千分位定点）。</param>
        /// <param name="height">占位高度（千分位定点）。</param>
        /// <param name="color_id">外观颜色号——外观层内置色表按它取色。</param>
        public TG_Deco_Type(int type_id, string key, string asset_key, int radius, int height, int color_id)
        {
            Type_Id = type_id;
            Key = key;
            Asset_Key = asset_key;
            Radius = radius;
            Height = height;
            Color_Id = color_id;
        }

        /// <summary>
        /// 类型编号（1 起连续）——实例行按它引用类型。
        /// </summary>
        public int Type_Id
        {
            get;
        }

        /// <summary>
        /// 类型键（下划线分段）。
        /// </summary>
        public string Key
        {
            get;
        }

        /// <summary>
        /// 资产键——第一期留位，接真资产时使用。
        /// </summary>
        public string Asset_Key
        {
            get;
        }

        /// <summary>
        /// 占位半径（千分位定点）。
        /// </summary>
        public int Radius
        {
            get;
        }

        /// <summary>
        /// 占位高度（千分位定点）。
        /// </summary>
        public int Height
        {
            get;
        }

        /// <summary>
        /// 外观颜色号——外观层内置色表按它取色。
        /// </summary>
        public int Color_Id
        {
            get;
        }
    }
}
