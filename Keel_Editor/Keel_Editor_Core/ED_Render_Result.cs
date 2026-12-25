namespace Keel_Editor_Core
{
    /// <summary>
    /// CLI 地形渲染结果码——`ED_Map_Renderer.Render` 的返回面。
    /// `Render_OK` = 像素缓冲可用；`Render_Rejected` = 输入被拒（地图为空 / 尺寸非法 / 地形色缺尽）；`Render_Write_Failed` = 写盘失败。
    /// </summary>
    public enum ED_Render_Result
    {
        /// <summary>
        /// 渲染成功——像素缓冲可用。
        /// </summary>
        Render_OK = 0,

        /// <summary>
        /// 输入被拒——地图为空 / 尺寸非法 / 无可用地形色。
        /// </summary>
        Render_Rejected = 1,

        /// <summary>
        /// 写盘失败——PNG 编码或落盘异常。
        /// </summary>
        Render_Write_Failed = 2
    }
}
