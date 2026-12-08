namespace Keel_Main
{
    /// <summary>
    /// 装饰物实例——世界里的一个纯外观摆放物（类别 `deco`）。
    /// 逻辑层零消费：不进快照、不参与碰撞与任何判定；由外观层与编辑器渲染。
    /// 坐标语义与 `docs/asset-spec.md` §三 一致：X / Y 为平面坐标，Z 为高度。
    /// </summary>
    public readonly struct Deco_Instance
    {
        /// <summary>
        /// 类型号——指向实体数据集统一类型表中类别为 `deco` 的类型。
        /// </summary>
        public int Type_Id
        {
            get;
        }

        /// <summary>
        /// 平面 X（千分位定点）。
        /// </summary>
        public int X
        {
            get;
        }

        /// <summary>
        /// 平面 Y（千分位定点）——映射世界的 Z 轴。
        /// </summary>
        public int Y
        {
            get;
        }

        /// <summary>
        /// 高度 Z（千分位定点）。
        /// </summary>
        public int Z
        {
            get;
        }

        /// <summary>
        /// 朝向（千分位定点，弧度制）——绕会上方向旋转，0 = 正面朝 +X。
        /// </summary>
        public int Yaw
        {
            get;
        }

        /// <summary>
        /// 缩放（千分位定点，1000 = 原尺寸）。
        /// </summary>
        public int Scale
        {
            get;
        }

        /// <summary>
        /// 构造实例——只由解析器调用。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="x">平面 X。</param>
        /// <param name="y">平面 Y。</param>
        /// <param name="z">高度 Z。</param>
        /// <param name="yaw">朝向。</param>
        /// <param name="scale">缩放。</param>
        public Deco_Instance(int type_id, int x, int y, int z, int yaw, int scale)
        {
            Type_Id = type_id;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Scale = scale;
        }
    }

    /// <summary>
    /// 装饰物集合契约——`Kind:Deco_Set` 的只读查询面。
    /// 类型表不在本面内：deco 类型住在实体数据集统一类型表（`docs/entity-set.md` §七），
    /// 消费者按 <see cref="Deco_Instance.Type_Id"/> 去数据集取类型参数。
    /// </summary>
    public interface I_Deco_Set
    {
        /// <summary>
        /// 实例数——渲染与校验的数量判据。
        /// </summary>
        int Count
        {
            get;
        }

        /// <summary>
        /// 最近一次装载的失败原因——成功时为空串。
        /// </summary>
        string Last_Error
        {
            get;
        }

        /// <summary>
        /// 按序号取实例——文件内顺序即绘制顺序。
        /// </summary>
        /// <param name="index">实例序号（0 起）。</param>
        /// <returns>实例；越界返回 null（查询不命中是正常态，不出声）。</returns>
        Deco_Instance? Get_Instance(int index);
    }
}
