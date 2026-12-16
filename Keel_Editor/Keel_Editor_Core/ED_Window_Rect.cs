namespace Keel_Editor_Core
{
    /// <summary>
    /// 窗口位置尺寸——屏幕坐标（像素）四参；配置落盘与越界钳制共用同一个值形态。
    /// </summary>
    public struct ED_Window_Rect
    {
        /// <summary>
        /// 窗口左上角屏幕 X。
        /// </summary>
        public int X { get; set; }

        /// <summary>
        /// 窗口左上角屏幕 Y。
        /// </summary>
        public int Y { get; set; }

        /// <summary>
        /// 窗口宽度。
        /// </summary>
        public int Width { get; set; }

        /// <summary>
        /// 窗口高度。
        /// </summary>
        public int Height { get; set; }
    }
}
