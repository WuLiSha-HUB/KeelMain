namespace Keel_Main
{
    /// <summary>
    /// 3D 判定烘焙包读取结果——解析路径的完整出口，不给「静默失败」留空档。
    /// 校验清单与码的对应 → ccbp:Project/Keel/design-3d.md §五 5.7。
    /// </summary>
    public enum K3D_Pack_Read_Result
    {
        /// <summary>
        /// 读取成功——包对象已按全量校验构造。
        /// </summary>
        Read_OK,

        /// <summary>
        /// 协议不符——版本头缺失或协议主版本与当前程序集不一致。
        /// </summary>
        Read_Fail_Protocol,

        /// <summary>
        /// 载体种类不符——Kind 缺失或不为 Collision_Pack。
        /// </summary>
        Read_Fail_Kind,

        /// <summary>
        /// 包头非法——#Binary 标记 / #Pack / Name / #Groups / Count / 组序号连续性不符。
        /// </summary>
        Read_Fail_Header,

        /// <summary>
        /// 组表非法——组表行列数或数值解析不符、Count 与行数不等。
        /// </summary>
        Read_Fail_Groups,

        /// <summary>
        /// 组键非法——组键 / 类别为空、含保留字符或空白，或组键包内重复。
        /// </summary>
        Read_Fail_Group_Key,

        /// <summary>
        /// 数据体长度不符——二进制体长度不等于头段推出的总长。
        /// </summary>
        Read_Fail_Length,

        /// <summary>
        /// 数值越界——球数超出 u16 球号上限 65535。
        /// </summary>
        Read_Fail_Value,

        /// <summary>
        /// 语义校验拒绝——K3D_Group_Type / K3D_Pack 构造抛异常（语义校验的唯一校验点）。
        /// </summary>
        Read_Fail_Semantic
    }
}
