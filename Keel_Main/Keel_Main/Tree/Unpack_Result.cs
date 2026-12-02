namespace Keel_Main
{
    /// <summary>
    /// 数据区整区恢复结果——Set_Unpack 的门禁结论。
    /// 任一门禁不过即整体不写入（禁止部分写入）。
    /// </summary>
    public enum Unpack_Result
    {
        /// <summary>
        /// 校验全过，数据已整体写入。
        /// </summary>
        Unpack_OK,

        /// <summary>
        /// 格式非法（段落头缺失 / 数值不可解析 / 计数不符）。
        /// </summary>
        Unpack_Fail_Format,

        /// <summary>
        /// 协议不兼容（打包头的协议主版本与当前 Tree 不一致）。
        /// </summary>
        Unpack_Fail_Protocol,

        /// <summary>
        /// 块清单不符（ID 缺失 / 多出 / 类型或长度与当前注册不一致）。
        /// </summary>
        Unpack_Fail_Block
    }
}
