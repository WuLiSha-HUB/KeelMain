namespace Keel_Main
{
    /// <summary>
    /// 帧回读结果——录像读取的门禁结论。
    /// </summary>
    public enum Frame_Read_Result
    {
        /// <summary>
        /// 读取成功——帧序列已按稀疏规则的逆运算补齐空帧。
        /// </summary>
        Read_OK = 0,

        /// <summary>
        /// 文件缺失——录像目录或帧数据文件不存在。
        /// </summary>
        Read_Fail_Missing = 1,

        /// <summary>
        /// 格式非法——行形态不符序列化规范，或版本头缺失。
        /// </summary>
        Read_Fail_Format = 2,

        /// <summary>
        /// 帧号乱序——帧标题未严格递增（重复或回退），无法还原帧序。
        /// </summary>
        Read_Fail_Order = 3,

        /// <summary>
        /// 协议不符——录像的协议主版本与当前内核不一致。
        /// </summary>
        Read_Fail_Protocol = 4
    }
}
