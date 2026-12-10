using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 区域基类——六个主区域共用的装载与刷新入口（口径 → docs/editor-ui.md §二 / §七）。
    /// 子类只在自己的 `_Ready` 取节点、在 `Refresh` 里改属性：不建树、不改节点名、不自持数据副本。
    /// 同一区域可同时存在于主界面与浮动窗（各自一个实例，读同一份工作区数据）。
    /// </summary>
    public partial class EDG_Region : Control
    {
        /// <summary>
        /// 工作区——由根节点在装载完成后注入；未注入时为空。
        /// </summary>
        protected ED_Workspace? Workspace
        {
            get;
            private set;
        }

        /// <summary>
        /// 编辑模型——装载完成后由根节点注入；类型与实例的读面以它为准（工作区只留地图与装载诊断）。
        /// </summary>
        protected ED_Edit_Model? Model
        {
            get;
            private set;
        }

        /// <summary>
        /// 一次绑定两份数据并刷新内容——区域被主界面与浮动窗各持一份实例，各自调用。
        /// 分两次绑定会让先绑的那次刷新读到空模型（虚报告警），因此两件同时注入。
        /// </summary>
        /// <param name="workspace">编辑器工作区。</param>
        /// <param name="model">编辑模型。</param>
        public void Bind_Data(ED_Workspace workspace, ED_Edit_Model model)
        {
            Workspace = workspace;
            Model = model;
            Refresh();
        }

        /// <summary>
        /// 按当前工作区刷新区域内容——基类无内容，子类覆盖。
        /// </summary>
        public virtual void Refresh()
        {
        }
    }
}
