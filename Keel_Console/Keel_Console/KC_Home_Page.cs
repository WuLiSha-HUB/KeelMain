using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 概览页——上方实例列表（活动与已死），下方 console 自身信息汇总。
    /// 自信息为预制键值行，更新只改对应值格，不整体重写。
    /// </summary>
    internal sealed class KC_Home_Page : UserControl
    {
        /// <summary>
        /// 自信息行序——键名同时是更新时的查找键。
        /// </summary>
        private static readonly string[] Info_Keys =
        {
            "版本",
            "编译时间",
            "哈希",
            "运行时长",
            "活动实例",
            "累积发现",
            "观测目录"
        };

        /// <summary>
        /// 实例列表视图。
        /// </summary>
        private readonly KC_Instance_List_View _list_view;

        /// <summary>
        /// 自信息值格——键名到值标签。
        /// </summary>
        private readonly Dictionary<string, Label> _info_values;

        /// <summary>
        /// 构造概览页——上下两段，上列表下键值信息。
        /// </summary>
        public KC_Home_Page()
        {
            _info_values = new Dictionary<string, Label>();

            _list_view = new KC_Instance_List_View();
            _list_view.Dock = DockStyle.Fill;

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 2;
            table.RowCount = Info_Keys.Length;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < Info_Keys.Length; i = i + 1)
            {
                table.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
                Label key_label = new Label();
                key_label.Text = Info_Keys[i] + "：";
                key_label.Dock = DockStyle.Fill;
                key_label.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
                Label value_label = new Label();
                value_label.Text = string.Empty;
                value_label.Dock = DockStyle.Fill;
                value_label.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
                value_label.AutoEllipsis = true;
                table.Controls.Add(key_label, 0, i);
                table.Controls.Add(value_label, 1, i);
                _info_values.Add(Info_Keys[i], value_label);
            }

            Panel info_panel = new Panel();
            info_panel.Dock = DockStyle.Bottom;
            info_panel.Height = 200;
            info_panel.Padding = new Padding(8, 6, 8, 6);
            info_panel.Controls.Add(table);

            Controls.Add(_list_view);
            Controls.Add(info_panel);
        }

        /// <summary>
        /// 填实例列表。
        /// </summary>
        /// <param name="sessions">会话列表（活动在前）。</param>
        public void Fill(List<KC_Instance_Session> sessions)
        {
            _list_view.Fill(sessions);
        }

        /// <summary>
        /// 更新一项自信息——键不存在即忽略，值未变即不动控件。
        /// </summary>
        /// <param name="key">行键名。</param>
        /// <param name="value">值文本。</param>
        public void Set_Info_Item(string key, string value)
        {
            Label? label;
            if (_info_values.TryGetValue(key, out label) == false)
            {
                return;
            }
            if (string.Equals(label.Text, value, StringComparison.Ordinal) == true)
            {
                return;
            }
            label.Text = value;
        }
    }
}
