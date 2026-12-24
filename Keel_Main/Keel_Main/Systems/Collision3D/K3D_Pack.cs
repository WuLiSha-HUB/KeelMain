using System;

namespace Keel_Main
{
    /// <summary>
    /// 包——一份 clip 一个独立包：组类型集合，按 Key 索引；装配期注入、只读、不进快照（静态层）。
    /// 外部烘焙生成；文件格式 → ccbp:Project/Keel/design-3d.md §五 5.7（K146 定案）· 读取器 K3D_Pack_Reader。
    /// </summary>
    public sealed class K3D_Pack
    {
        /// <summary>
        /// 包键——包表内的唯一名（小写点分）。
        /// </summary>
        public string Pack_Key
        {
            get;
        }

        /// <summary>
        /// 组类型集合——包内按组键索引（组键包内唯一）。
        /// </summary>
        public K3D_Group_Type[] Group_Types
        {
            get;
        }

        /// <summary>
        /// 构造包——组类型非空且组键包内唯一，非法即抛异常拒装。
        /// </summary>
        /// <param name="pack_key">包键；空即抛异常。</param>
        /// <param name="group_types">组类型集合；null 或含 null 元素即抛异常。</param>
        public K3D_Pack(string pack_key, K3D_Group_Type[] group_types)
        {
            if (string.IsNullOrEmpty(pack_key) == true)
            {
                throw new ArgumentNullException("pack_key", "包键不可为空");
            }
            if (group_types == null)
            {
                throw new ArgumentNullException("group_types", "组类型集合不可为 null ｜ pack=" + pack_key);
            }
            for (int i = 0; i < group_types.Length; i = i + 1)
            {
                if (group_types[i] == null)
                {
                    throw new ArgumentException("组类型不可为 null ｜ pack=" + pack_key + " ｜ index=" + i.ToString(), "group_types");
                }
                for (int j = 0; j < i; j = j + 1)
                {
                    if (string.Equals(group_types[j].Group_Key, group_types[i].Group_Key, StringComparison.Ordinal) == true)
                    {
                        throw new ArgumentException("组键重复 ｜ pack=" + pack_key + " ｜ group=" + group_types[i].Group_Key, "group_types");
                    }
                }
            }
            Pack_Key = pack_key;
            Group_Types = group_types;
        }
    }
}
