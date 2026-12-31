namespace Keel_Main
{
    /// <summary>
    /// 槽位触发请求——3D 判定组服务内部的槽位载体（不外传；对外的回调载荷是 <see cref="KEV_Event"/>）。
    /// </summary>
    public readonly struct K3D_Slot_Request
    {
        /// <summary>
        /// 槽位类别——生成时 / 销毁时 / 碰撞时。
        /// </summary>
        public K3D_Slot_Kind Slot
        {
            get;
        }

        /// <summary>
        /// 触发方组槽号（1 起）。
        /// </summary>
        public int Group_Slot
        {
            get;
        }

        /// <summary>
        /// 碰撞方组槽号（仅碰撞时槽位；生成时 / 销毁时槽位为 0）。
        /// </summary>
        public int Other_Slot
        {
            get;
        }

        /// <summary>
        /// 槽位 Key——生成组实体时注入的字符 Key（空 = 不响应，不会出现在请求里）。
        /// </summary>
        public string Key
        {
            get;
        }

        /// <summary>
        /// 接触点 X（千分位定点 · 两形状最近点对中点；生成时 / 销毁时槽位为 0）。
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
        /// 单位法线 X（千分位定点 · 模 1000 · 带事件方指向被命中方 · 生成时 / 销毁时槽位为 0）。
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
        /// 构造槽位请求。
        /// </summary>
        /// <param name="slot">槽位类别。</param>
        /// <param name="group_slot">触发方组槽号（须 ≥ 1）。</param>
        /// <param name="other_slot">碰撞方组槽号（须 ≥ 0）。</param>
        /// <param name="key">槽位 Key（不可为空）。</param>
        /// <param name="contact_x">接触点 X。</param>
        /// <param name="contact_y">接触点 Y。</param>
        /// <param name="contact_z">接触点 Z。</param>
        /// <param name="dir_x">方向 X。</param>
        /// <param name="dir_y">方向 Y。</param>
        /// <param name="dir_z">方向 Z。</param>
        /// <param name="normal_x">单位法线 X。</param>
        /// <param name="normal_y">单位法线 Y。</param>
        /// <param name="normal_z">单位法线 Z。</param>
        public K3D_Slot_Request(
            K3D_Slot_Kind slot,
            int group_slot,
            int other_slot,
            string key,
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
            if (group_slot < 1)
            {
                throw new System.ArgumentOutOfRangeException("group_slot", "组槽号须 ≥ 1");
            }
            if (other_slot < 0)
            {
                throw new System.ArgumentOutOfRangeException("other_slot", "碰撞方组槽号不可为负");
            }
            if (string.IsNullOrEmpty(key) == true)
            {
                throw new System.ArgumentNullException("key", "槽位 Key 不可为空");
            }
            Slot = slot;
            Group_Slot = group_slot;
            Other_Slot = other_slot;
            Key = key;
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
