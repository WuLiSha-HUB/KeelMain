using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 日志条目解析测试——五段拆分 / 帧外条目 / 内容多段合并 / 非条目行。
    /// </summary>
    public class KC_Log_Entry_Tests
    {
        /// <summary>
        /// 条目行——拆出序号与五段。
        /// </summary>
        [Fact]
        public void Parse_Should_Split_Entry()
        {
            KC_Log_Entry? entry = KC_Log_Entry.Parse("1:INFO|15|16_53_37.571|Keel_Core|内核启动 ｜ seed=host_demo");
            Assert.NotNull(entry);
            Assert.Equal("1", entry!.Sequence);
            Assert.Equal("INFO", entry.Level);
            Assert.Equal("15", entry.Frame);
            Assert.Equal("16_53_37.571", entry.Time);
            Assert.Equal("Keel_Core", entry.From);
            Assert.Equal("内核启动 ｜ seed=host_demo", entry.Context);
        }

        /// <summary>
        /// 帧外条目——帧号段为空。
        /// </summary>
        [Fact]
        public void Parse_Should_Keep_Entry_Without_Frame()
        {
            KC_Log_Entry? entry = KC_Log_Entry.Parse("2:WARN||16_53_40.100|K_Log|落盘异常汇总");
            Assert.NotNull(entry);
            Assert.Equal(string.Empty, entry!.Frame);
            Assert.Equal("WARN", entry.Level);
        }

        /// <summary>
        /// 内容含额外竖线——第五段及其后合并为内容。
        /// </summary>
        [Fact]
        public void Parse_Should_Merge_Extra_Context_Segments()
        {
            KC_Log_Entry? entry = KC_Log_Entry.Parse("3:ERR||16_53_41.000|Keel_Core|异常 a|b|c");
            Assert.NotNull(entry);
            Assert.Equal("异常 a|b|c", entry!.Context);
        }

        /// <summary>
        /// 非条目行——标题行与普通文本都返回 null。
        /// </summary>
        [Fact]
        public void Parse_Should_Reject_Non_Entry()
        {
            Assert.Null(KC_Log_Entry.Parse("#Log"));
            Assert.Null(KC_Log_Entry.Parse("这是一行不是条目的文本"));
            Assert.Null(KC_Log_Entry.Parse(string.Empty));
        }
    }
}
