namespace Keel_Editor_Core
{
    /// <summary>
    /// 相机位姿——轨道相机换算结果的只读形态：眼睛位置（世界 ×1000）与朝向（单位向量 ×1000）。
    /// 由 <see cref="ED_Camera_Math.Get_Pose"/> 从 <see cref="ED_Camera_State"/> 算出，GUI 只做施加。
    /// </summary>
    public struct ED_Camera_Pose
    {
        /// <summary>
        /// 眼睛世界 X（引擎单位 ×1000）。
        /// </summary>
        public int Eye_X { get; set; }

        /// <summary>
        /// 眼睛世界 Y（引擎单位 ×1000·高度）。
        /// </summary>
        public int Eye_Y { get; set; }

        /// <summary>
        /// 眼睛世界 Z（引擎单位 ×1000）。
        /// </summary>
        public int Eye_Z { get; set; }

        /// <summary>
        /// 朝向 X（单位向量 ×1000）。
        /// </summary>
        public int Forward_X { get; set; }

        /// <summary>
        /// 朝向 Y（单位向量 ×1000）。
        /// </summary>
        public int Forward_Y { get; set; }

        /// <summary>
        /// 朝向 Z（单位向量 ×1000）。
        /// </summary>
        public int Forward_Z { get; set; }
    }
}
