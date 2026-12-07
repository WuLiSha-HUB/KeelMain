namespace TG_Game
{
    /// <summary>
    /// 装饰物实例——一个摆放位置：类型引用 + 世界坐标 + 朝向 + 缩放。
    /// 坐标是世界坐标千分位定点（编辑器期已吸附地面），运行期不再重算吸附；
    /// 本结构与逻辑层无关，逻辑层不读它——装饰物不参与碰撞、不占数据区块。
    /// </summary>
    public struct TG_Deco_Instance
    {
        /// <summary>
        /// 类型编号（1 起）——指向 <see cref="TG_Deco_Type.Type_Id"/>。
        /// </summary>
        public int Type_Id;

        /// <summary>
        /// 世界坐标 X（千分位定点）。
        /// </summary>
        public int X;

        /// <summary>
        /// 世界坐标 Y（千分位定点）。
        /// </summary>
        public int Y;

        /// <summary>
        /// 世界坐标 Z（千分位定点）——地面高度，装配期取格点高度填好。
        /// </summary>
        public int Z;

        /// <summary>
        /// 朝向（千分位角度：0..999 对应 0..359.9 度）。
        /// </summary>
        public int Yaw;

        /// <summary>
        /// 缩放（千分位，1000 = 原始尺寸）。
        /// </summary>
        public int Scale;

        /// <summary>
        /// 构造一个实例。
        /// </summary>
        /// <param name="type_id">类型编号。</param>
        /// <param name="x">世界坐标 X（千分位定点）。</param>
        /// <param name="y">世界坐标 Y（千分位定点）。</param>
        /// <param name="z">世界坐标 Z（千分位定点）。</param>
        /// <param name="yaw">朝向（千分位角度）。</param>
        /// <param name="scale">缩放（千分位）。</param>
        public TG_Deco_Instance(int type_id, int x, int y, int z, int yaw, int scale)
        {
            Type_Id = type_id;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Scale = scale;
        }
    }
}
