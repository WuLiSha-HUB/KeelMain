using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 窗口规格与条目——默认值、条目列表与回调挂接（分层判据 Core 单测层 · K98）。
    /// 负例：默认值漂移 / 回调不收键 / 条目数与规格不等即红。
    /// </summary>
    public sealed class ED_Window_Spec_Tests
    {
        /// <summary>
        /// 规格默认值——键与标题为空串，位置零，尺寸 320×420，条目为空数组（非 null）。
        /// </summary>
        [Fact]
        public void Spec_Defaults_Should_Be_Stable()
        {
            ED_Window_Spec spec = new ED_Window_Spec();
            Assert.Equal(string.Empty, spec.Key);
            Assert.Equal(string.Empty, spec.Title);
            Assert.Equal(0, spec.X);
            Assert.Equal(0, spec.Y);
            Assert.Equal(320, spec.Width);
            Assert.Equal(420, spec.Height);
            Assert.NotNull(spec.Items);
            Assert.Empty(spec.Items);
        }

        /// <summary>
        /// 条目默认值——可用为真、无回调。
        /// </summary>
        [Fact]
        public void Item_Defaults_Should_Be_Enabled_Without_Command()
        {
            ED_Window_Item item = new ED_Window_Item();
            Assert.Equal(string.Empty, item.Key);
            Assert.Equal(string.Empty, item.Text);
            Assert.True(item.Enabled);
            Assert.Null(item.Command);
        }

        /// <summary>
        /// 条目列表与回调挂接——条目数 == 规格条数；键原样传进 Command；置灰条目的回调为空。
        /// </summary>
        [Fact]
        public void Items_Should_Carry_Command_Key()
        {
            string received = string.Empty;
            ED_Window_Item first = new ED_Window_Item();
            first.Key = "first";
            first.Text = "第一项";
            first.Command = delegate (string key) { received = key; };
            ED_Window_Item second = new ED_Window_Item();
            second.Key = "second";
            second.Text = "第二项";
            second.Enabled = false;
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = "spec.test";
            spec.Items = new ED_Window_Item[] { first, second };
            Assert.Equal(2, spec.Items.Length);
            ED_Window_Content_Delegate? command = spec.Items[0].Command;
            Assert.NotNull(command);
            command!("first");
            Assert.Equal("first", received);
            Assert.False(spec.Items[1].Enabled);
            Assert.Null(spec.Items[1].Command);
        }
    }
}
