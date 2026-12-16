using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// Log 页——过程与缺失的留痕：装载摘要 / 缺失资产逐条 / 编辑动作与保存结论（口径 → docs/editor-ui.md §五）。
    /// 数据来源只有一处：<see cref="EDG_Log"/>；本页不另存副本，Refresh 按版本号整篇重画。
    /// 页签默认激活「模式」页；Log 页未激活时警告由页签角标可见（计数源 → <see cref="EDG_Log.Get_Warn_Count"/>）。
    /// </summary>
    public partial class EDG_Page_Log : EDG_Region
    {
        /// <summary>
        /// 正文控件——RichTextLabel 单节点承载全部条目，运行时不建新节点。
        /// </summary>
        private RichTextLabel _text = null!;

        /// <summary>
        /// 已经画过的版本号——同版本不重复重画（日志高频追加时不抖）。
        /// </summary>
        private int _shown_version = -1;

        /// <summary>
        /// 进入场景树：取正文控件（tscn 预置）。
        /// </summary>
        public override void _Ready()
        {
            _text = GetNode<RichTextLabel>("Log_Box/EDG_Log_Text");
        }

        /// <summary>
        /// 按当前缓冲刷新正文——版本未变即返回，不做无谓重排。
        /// </summary>
        public override void Refresh()
        {
            int version = EDG_Log.Get_Version();
            if (version == _shown_version)
            {
                return;
            }
            _shown_version = version;
            _text.Text = EDG_Log.Get_Text();
        }
        /// <summary>
        /// 每帧跟随日志缓冲的版本号重绘——只在可见时做，版本未变由 Refresh 自行短路（不抖、不空转）。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            if (Visible == false)
            {
                return;
            }
            Refresh();
        }
    }
}
