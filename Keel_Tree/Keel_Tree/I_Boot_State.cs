namespace Keel_Tree
{
    /// <summary>
    /// 启动态契约——内核的起点：在启动帧（第 -1 帧）完成游戏初始化（建块 → 建装置 → 拉起首态）。
    /// 内核在启动帧之前向启动态注入自身，启动态据此使用内核的全部能力（创建 / 销毁 / 数据区）。
    /// 本接口即「可替换起点」的准入面——能交给内核当起点的，必须自己完成装配。
    /// </summary>
    public interface I_Boot_State : I_State_Unit
    {
        /// <summary>
        /// 接收内核入口——内核在启动帧之前调用一次。
        /// </summary>
        /// <param name="core">内核入口。</param>
        void Set_Core(I_Core core);
    }
}
