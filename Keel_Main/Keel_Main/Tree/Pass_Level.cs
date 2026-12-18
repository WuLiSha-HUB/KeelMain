namespace Keel_Main
{
    /// <summary>
    /// 通行等级——子格通行位图的取值（2 bit）；等级逐级包含，高等级覆盖低等级。
    /// </summary>
    public enum Pass_Level : int
    {
        /// <summary>
        /// 无限制——步行 / 飞行 / 位移 / 存在全可。
        /// </summary>
        Pass_Free = 0,

        /// <summary>
        /// 不可步行——步行与寻路过不去；飞行 / 位移类能力可越过。
        /// </summary>
        Block_Walk = 1,

        /// <summary>
        /// 不可飞行——步行 / 飞行 / 位移全过不去；技能可施放、投射物可进入。
        /// </summary>
        Block_Fly = 2,

        /// <summary>
        /// 不可存在——等价于地图外，视作该位置不存在。
        /// </summary>
        Block_Exist = 3
    }
}
