namespace Keel_Main
{
    /// <summary>
    /// 通用事件载荷——事件派发模块的统一入参（全局通用：碰撞命中 / 技能 / 购买 / 对话 同一结构）。
    /// 不含胶囊体私有语义（组槽号 / 形状 / 槽位类别）——由 3D 胶囊机制内部转换后产出。
    /// </summary>
    public readonly struct KEV_Event
    {
        /// <summary>
        /// 事件 Key——寻路键。
        /// </summary>
        public string Key
        {
            get;
        }

        /// <summary>
        /// 来源实体号——带事件方胶囊的归属实体（0 = 无归属）。
        /// </summary>
        public int Source_Entity
        {
            get;
        }

        /// <summary>
        /// 目标实体号——被命中方胶囊的归属实体（0 = 无归属）。
        /// </summary>
        public int Target_Entity
        {
            get;
        }

        /// <summary>
        /// 接触点 X（千分位定点 · 两形状最近点对中点）。
        /// </summary>
        public long Contact_X
        {
            get;
        }

        /// <summary>
        /// 接触点 Y（千分位定点）。
        /// </summary>
        public long Contact_Y
        {
            get;
        }

        /// <summary>
        /// 接触点 Z（千分位定点）。
        /// </summary>
        public long Contact_Z
        {
            get;
        }

        /// <summary>
        /// 方向 X（千分位定点 · 未归一化 · 带事件方指向被命中方）。
        /// </summary>
        public long Dir_X
        {
            get;
        }

        /// <summary>
        /// 方向 Y（千分位定点 · 未归一化）。
        /// </summary>
        public long Dir_Y
        {
            get;
        }

        /// <summary>
        /// 方向 Z（千分位定点 · 未归一化）。
        /// </summary>
        public long Dir_Z
        {
            get;
        }

        /// <summary>
        /// 单位法线 X（千分位定点 · 模 1000 · 带事件方指向被命中方 · 最近点重合退化取 (0, 0, 1000)）。
        /// </summary>
        public long Normal_X
        {
            get;
        }

        /// <summary>
        /// 单位法线 Y（千分位定点 · 模 1000）。
        /// </summary>
        public long Normal_Y
        {
            get;
        }

        /// <summary>
        /// 单位法线 Z（千分位定点 · 模 1000）。
        /// </summary>
        public long Normal_Z
        {
            get;
        }

        /// <summary>
        /// 构造事件载荷。
        /// </summary>
        /// <param name="key">事件 Key（不可为空）。</param>
        /// <param name="source_entity">来源实体号（不可为负）。</param>
        /// <param name="target_entity">目标实体号（不可为负）。</param>
        /// <param name="contact_x">接触点 X。</param>
        /// <param name="contact_y">接触点 Y。</param>
        /// <param name="contact_z">接触点 Z。</param>
        /// <param name="dir_x">方向 X。</param>
        /// <param name="dir_y">方向 Y。</param>
        /// <param name="dir_z">方向 Z。</param>
        /// <param name="normal_x">单位法线 X。</param>
        /// <param name="normal_y">单位法线 Y。</param>
        /// <param name="normal_z">单位法线 Z。</param>
        public KEV_Event(
            string key,
            int source_entity,
            int target_entity,
            long contact_x,
            long contact_y,
            long contact_z,
            long dir_x,
            long dir_y,
            long dir_z,
            long normal_x,
            long normal_y,
            long normal_z)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                throw new System.ArgumentNullException("key", "事件 Key 不可为空");
            }
            if (source_entity < 0)
            {
                throw new System.ArgumentOutOfRangeException("source_entity", "来源实体号不可为负");
            }
            if (target_entity < 0)
            {
                throw new System.ArgumentOutOfRangeException("target_entity", "目标实体号不可为负");
            }
            Key = key;
            Source_Entity = source_entity;
            Target_Entity = target_entity;
            Contact_X = contact_x;
            Contact_Y = contact_y;
            Contact_Z = contact_z;
            Dir_X = dir_x;
            Dir_Y = dir_y;
            Dir_Z = dir_z;
            Normal_X = normal_x;
            Normal_Y = normal_y;
            Normal_Z = normal_z;
        }
    }
}
