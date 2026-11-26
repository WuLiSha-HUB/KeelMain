using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 双缓冲列表控件——<see cref="ListView.DoubleBuffered"/> 为 protected，派生以开启。
    /// 消除批量增删行与滚动时的重绘闪烁（`WinForms` exp §三.4 渲染性能）。
    /// </summary>
    internal sealed class KC_Buffered_List_View : ListView
    {
        /// <summary>
        /// 构造——开启双缓冲。
        /// </summary>
        public KC_Buffered_List_View()
        {
            DoubleBuffered = true;
        }
    }
}
