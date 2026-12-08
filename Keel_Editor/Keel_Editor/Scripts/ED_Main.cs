using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑器界面根节点——骨架阶段只打印数据面版本。
    /// 渲染 / 拾取 / 镜头 / 面板在 K60–K65 逐条落地。
    /// </summary>
    public partial class ED_Main : Node3D
    {
        /// <summary>
        /// 引擎就绪——打印数据面版本，证明 Core 引用链打通。
        /// </summary>
        public override void _Ready()
        {
            GD.Print("keel_editor " + EDC_App_Info.Get_Version());
        }
    }
}
