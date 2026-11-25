using System;
using System.Drawing;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 配置页——console 自身配置项（自动开详细模式 / 轮询周期 / 日志上限）。
    /// </summary>
    internal sealed class KC_Config_Page : UserControl
    {
        /// <summary>
        /// 自动开详细模式开关。
        /// </summary>
        private readonly CheckBox _auto_debug_box;

        /// <summary>
        /// 轮询周期输入。
        /// </summary>
        private readonly NumericUpDown _poll_spin;

        /// <summary>
        /// 日志上限输入。
        /// </summary>
        private readonly NumericUpDown _limit_spin;

        /// <summary>
        /// 状态标签。
        /// </summary>
        private readonly Label _status_label;

        /// <summary>
        /// 构造配置页。
        /// </summary>
        public KC_Config_Page()
        {
            _auto_debug_box = new CheckBox();
            _auto_debug_box.Text = "发现实例后自动开启详细模式";
            _auto_debug_box.Location = new Point(16, 20);
            _auto_debug_box.AutoSize = true;

            Label poll_label = new Label();
            poll_label.Text = "轮询周期（毫秒）";
            poll_label.Location = new Point(16, 60);
            poll_label.AutoSize = true;

            _poll_spin = new NumericUpDown();
            _poll_spin.Location = new Point(200, 57);
            _poll_spin.Width = 120;
            _poll_spin.Minimum = 100;
            _poll_spin.Maximum = 60000;
            _poll_spin.Increment = 100;

            Label limit_label = new Label();
            limit_label.Text = "日志累积上限（行）";
            limit_label.Location = new Point(16, 94);
            limit_label.AutoSize = true;

            _limit_spin = new NumericUpDown();
            _limit_spin.Location = new Point(200, 91);
            _limit_spin.Width = 120;
            _limit_spin.Minimum = 100;
            _limit_spin.Maximum = 100000;
            _limit_spin.Increment = 500;

            Button save_button = new Button();
            save_button.Text = "保存";
            save_button.Width = 90;
            save_button.Height = 32;
            save_button.Location = new Point(16, 132);
            save_button.Click += On_Save_Clicked;

            _status_label = new Label();
            _status_label.Location = new Point(120, 138);
            _status_label.AutoSize = true;
            _status_label.Text = string.Empty;

            Label path_label = new Label();
            path_label.Location = new Point(16, 176);
            path_label.AutoSize = true;
            path_label.Text = "配置文件：" + KC_Paths.Config_File;

            Controls.Add(_auto_debug_box);
            Controls.Add(poll_label);
            Controls.Add(_poll_spin);
            Controls.Add(limit_label);
            Controls.Add(_limit_spin);
            Controls.Add(save_button);
            Controls.Add(_status_label);
            Controls.Add(path_label);
        }

        /// <summary>
        /// 请求保存配置。
        /// </summary>
        public event EventHandler? Save_Requested;

        /// <summary>
        /// 把配置值填进界面控件。
        /// </summary>
        /// <param name="config">配置对象。</param>
        public void Load_From(KC_Config config)
        {
            _auto_debug_box.Checked = config.Auto_Debug;
            _poll_spin.Value = Clamp(config.Poll_Ms, _poll_spin.Minimum, _poll_spin.Maximum);
            _limit_spin.Value = Clamp(config.Log_Limit, _limit_spin.Minimum, _limit_spin.Maximum);
        }

        /// <summary>
        /// 把界面值写回配置对象并落盘。
        /// </summary>
        /// <param name="config">配置对象。</param>
        public void Save_To(KC_Config config)
        {
            config.Auto_Debug = _auto_debug_box.Checked;
            config.Poll_Ms = (int)_poll_spin.Value;
            config.Log_Limit = (int)_limit_spin.Value;
            config.Save();
        }

        /// <summary>
        /// 设状态提示文本。
        /// </summary>
        /// <param name="text">提示文本。</param>
        public void Set_Status(string text)
        {
            _status_label.Text = text;
        }

        /// <summary>
        /// 把值夹到控件允许区间。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="min">下界。</param>
        /// <param name="max">上界。</param>
        /// <returns>夹取结果。</returns>
        private static decimal Clamp(int value, decimal min, decimal max)
        {
            decimal result = value;
            if (result < min)
            {
                result = min;
            }
            if (result > max)
            {
                result = max;
            }
            return result;
        }

        /// <summary>
        /// 保存按钮——外抛给主窗。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Save_Clicked(object? sender, EventArgs e)
        {
            EventHandler? handler = Save_Requested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
