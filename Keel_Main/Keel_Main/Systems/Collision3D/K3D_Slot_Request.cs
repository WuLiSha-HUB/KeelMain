namespace Keel_Main
{
    /// <summary>
    /// 槽位触发请求——槽位 Key 非空时由 3D 判定组服务同步交给注入的接收方。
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
        /// 构造槽位请求。
        /// </summary>
        /// <param name="slot">槽位类别。</param>
        /// <param name="group_slot">触发方组槽号（须 ≥ 1）。</param>
        /// <param name="other_slot">碰撞方组槽号（须 ≥ 0）。</param>
        /// <param name="key">槽位 Key（不可为空）。</param>
        public K3D_Slot_Request(K3D_Slot_Kind slot, int group_slot, int other_slot, string key)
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
        }
    }
}
