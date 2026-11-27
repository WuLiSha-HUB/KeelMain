using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// Core 参数面板——键值行渲染：版本头两项 + Core 段各项（Units 段归 Unit 表格）。
    /// 全部固定键行在构造时预建，运行期只改值格、不建行；行序与对齐恒定，刷新不闪、不漏行。
    /// </summary>
    internal sealed class KC_Core_Panel : UserControl
    {
        /// <summary>
        /// 键列宽度。
        /// </summary>
        private const int Key_Column_Width = 220;

        /// <summary>
        /// 行高。
        /// </summary>
        private const int Row_Height = 22;

        /// <summary>
        /// 固定键集——版本头两项 + Core 九字段；顺序即显示顺序，构造时一次性建行。
        /// </summary>
        private static readonly string[] Fixed_Keys =
        {
            "Protocol",
            "Kind",
            "Run_State",
            "Frame_Index",
            "Pending_Count",
            "Pool_Watermark",
            "Step_Ms",
            "Frame_Cost_Ns",
            "Frame_Cost_Avg_Ns",
            "Frame_Cost_Max_Ns",
            "Random_Seed"
        };

        /// <summary>
        /// 键值表。
        /// </summary>
        private readonly TableLayoutPanel _table;

        /// <summary>
        /// 键名到值格——键唯一，行只此一次创建。
        /// </summary>
        private readonly Dictionary<string, Label> _value_labels;

        /// <summary>
        /// 键序——固定键在前，运行期遇到的未知键追加到末尾。
        /// </summary>
        private readonly List<string> _key_order;

        /// <summary>
        /// 构造面板——预建全部固定键行（此后只改值、不建行）。
        /// </summary>
        public KC_Core_Panel()
        {
            _value_labels = new Dictionary<string, Label>();
            _key_order = new List<string>();
            _table = new TableLayoutPanel();
            _table.Dock = DockStyle.Fill;
            _table.ColumnCount = 2;
            _table.RowCount = 0;
            _table.AutoScroll = true;
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Key_Column_Width));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            // 末尾填充行——吸收富余高度：TableLayoutPanel 会把多余高全给末行，否则最后一条数据行被拉伸。
            _table.RowCount = 1;
            _table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            for (int i = 0; i < Fixed_Keys.Length; i = i + 1)
            {
                Add_Row(Fixed_Keys[i]);
            }
            Controls.Add(_table);
        }

        /// <summary>
        /// 填一帧快照——按数据源键值设格；null 表示无选中（全部值清空）。
        /// </summary>
        /// <param name="snapshot">Core Info 快照；无选中为 null。</param>
        public void Fill(KC_Core_Snapshot? snapshot)
        {
            if (snapshot == null)
            {
                for (int i = 0; i < _key_order.Count; i = i + 1)
                {
                    Set_Value(_key_order[i], string.Empty);
                }
                return;
            }
            Set_Value("Protocol", snapshot.Protocol);
            Set_Value("Kind", snapshot.Kind);
            for (int i = 0; i < snapshot.Core_Items.Count; i = i + 1)
            {
                Set_Value(snapshot.Core_Items[i].Key, snapshot.Core_Items[i].Value);
            }
        }

        /// <summary>
        /// 设一格值——键不存在即补建一行（兜底未知键）；值未变即不动控件。
        /// </summary>
        /// <param name="key">键名。</param>
        /// <param name="value">值文本。</param>
        private void Set_Value(string key, string value)
        {
            Label? label;
            if (_value_labels.TryGetValue(key, out label) == false)
            {
                label = Add_Row(key);
            }
            string text = Format_Value(value);
            if (string.Equals(label.Text, text, StringComparison.Ordinal) == true)
            {
                return;
            }
            label.Text = text;
        }

        /// <summary>
        /// 值格式化——纯整数按三位一组加千分位；其余原样。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <returns>显示文本。</returns>
        private static string Format_Value(string value)
        {
            if (string.IsNullOrEmpty(value) == true)
            {
                return value;
            }
            long number;
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) == false)
            {
                return value;
            }
            return number.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 增一行——键标签与值标签并入表尾；各行列位与对齐同规则，行只此一次创建。
        /// </summary>
        /// <param name="key">键名。</param>
        /// <returns>该行的值格。</returns>
        private Label Add_Row(string key)
        {
            int index = _key_order.Count;
            _key_order.Add(key);
            _table.RowCount = _table.RowCount + 1;
            _table.RowStyles.Insert(index, new RowStyle(SizeType.Absolute, Row_Height));
            Label key_label = new Label();
            key_label.Text = key + "：";
            key_label.Dock = DockStyle.Fill;
            key_label.TextAlign = ContentAlignment.MiddleLeft;
            key_label.Margin = new Padding(4, 0, 4, 0);
            Label value_label = new Label();
            value_label.Text = string.Empty;
            value_label.Dock = DockStyle.Fill;
            value_label.TextAlign = ContentAlignment.MiddleLeft;
            value_label.AutoEllipsis = true;
            value_label.Margin = new Padding(4, 0, 4, 0);
            _table.Controls.Add(key_label, 0, index);
            _table.Controls.Add(value_label, 1, index);
            _value_labels.Add(key, value_label);
            return value_label;
        }
    }
}
