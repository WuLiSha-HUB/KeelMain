using System;
using System.Drawing;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 日志流视图——只读多行文本，显示拉取到的观测输出与日志。
    /// </summary>
    internal sealed class KC_Log_Stream_View : UserControl
    {
        /// <summary>
        /// 内部文本框。
        /// </summary>
        private readonly TextBox _text;

        /// <summary>
        /// 构造日志视图——等宽字体、双向滚动条。
        /// </summary>
        public KC_Log_Stream_View()
        {
            _text = new TextBox();
            _text.Dock = DockStyle.Fill;
            _text.Multiline = true;
            _text.ReadOnly = true;
            _text.ScrollBars = ScrollBars.Both;
            _text.WordWrap = false;
            _text.Font = new Font("Consolas", 9F);
            Controls.Add(_text);
        }

        /// <summary>
        /// 设正文——文本未变化即跳过（避免刷新闪烁）。
        /// </summary>
        /// <param name="text">正文。</param>
        public void Set_Text(string text)
        {
            if (string.Equals(_text.Text, text, StringComparison.Ordinal) == true)
            {
                return;
            }
            _text.Text = text;
        }
    }
}
