using System;

namespace Keel_Main
{
    /// <summary>
    /// 实体模板——静态配置：实体键、单元类型键与默认半径。
    /// 装配期由宿主注入，只读、不进快照（删掉它无法靠「快照 + 重算」还原，但它本身不是演进状态）。
    /// </summary>
    public readonly struct KE_Entity_Template
    {
        /// <summary>
        /// 实体键——实体服务的内部分类名，创建时按它查模板。
        /// </summary>
        public string Entity_Key
        {
            get;
        }

        /// <summary>
        /// 单元类型键——内核按键控创建实体壳时使用的注册表键。
        /// </summary>
        public string Unit_Key
        {
            get;
        }

        /// <summary>
        /// 默认半径（千分位定点）——实体圆的唯一来源，通用系统经模板查询取它。
        /// </summary>
        public long Radius
        {
            get;
        }

        /// <summary>
        /// 通行能力——实体属性（不是胶囊体属性）· 取值 walk / fly；影响静态墙判定 / 寻路 / 技能判定。
        /// </summary>
        public string Pass_Level
        {
            get;
        }

        /// <summary>
        /// 高度——胶囊两球球心距（千分位定点）；与半径一起派生 entity 胶囊组
        /// （下球心 (0,0,R) · 上球心 (0,0,R+H)）。
        /// </summary>
        public long Height
        {
            get;
        }

        /// <summary>
        /// 构造模板。
        /// </summary>
        /// <param name="entity_key">实体键；空即抛异常。</param>
        /// <param name="unit_key">单元类型键；空即抛异常。</param>
        /// <param name="radius">默认半径（千分位定点）；负值即抛异常。</param>
        /// <param name="pass_level">通行能力（walk / fly）；其余值即抛异常。</param>
        /// <param name="height">胶囊两球球心距（千分位定点）；负值即抛异常。</param>
        public KE_Entity_Template(string entity_key, string unit_key, long radius, string pass_level, long height)
        {
            if (string.IsNullOrEmpty(entity_key) == true)
            {
                throw new ArgumentNullException("entity_key", "实体键不可为空");
            }
            if (string.IsNullOrEmpty(unit_key) == true)
            {
                throw new ArgumentNullException("unit_key", "单元类型键不可为空");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            if (string.Equals(pass_level, "walk", StringComparison.Ordinal) == false && string.Equals(pass_level, "fly", StringComparison.Ordinal) == false)
            {
                throw new ArgumentOutOfRangeException("pass_level", "通行能力须为 walk 或 fly");
            }
            if (height < 0)
            {
                throw new ArgumentOutOfRangeException("height", "高度不可为负");
            }
            Entity_Key = entity_key;
            Unit_Key = unit_key;
            Radius = radius;
            Pass_Level = pass_level;
            Height = height;
        }
    }
}
