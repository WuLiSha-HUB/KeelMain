using System;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// console 自信息——见到的实例去重计数、运行时长文本。
    /// </summary>
    public class KC_App_Info_Tests
    {
        /// <summary>
        /// 同一通道名重复登记只计一次。
        /// </summary>
        [Fact]
        public void Note_Seen_Should_Deduplicate_By_Pipe()
        {
            KC_App_Info info = new KC_App_Info();
            info.Note_Seen("keel_obs_1_1");
            info.Note_Seen("keel_obs_1_1");
            info.Note_Seen("keel_obs_2_1");
            Assert.Equal(2, info.Seen_Count);
        }

        /// <summary>
        /// 运行时长文本——形如 <c>HH:mm:ss</c>，且版本串非空。
        /// </summary>
        [Fact]
        public void Uptime_Text_Should_Be_Well_Formed()
        {
            KC_App_Info info = new KC_App_Info();
            string text = info.Get_Uptime_Text();
            Assert.True(text.Length >= 8);
            Assert.Contains(":", text);
            Assert.NotEqual(string.Empty, KC_App_Info.Version_Text);
        }
        /// <summary>
        /// 版本串拆分——正常串给三段，缺分隔符即三段皆报「解析失败」。
        /// </summary>
        [Fact]
        public void Split_Version_Should_Parse_Or_Fail()
        {
            string[] parts = KC_App_Info.Split_Version("0.1.0+20261125164113.abc123");
            Assert.Equal("0.1.0", parts[0]);
            Assert.Equal("20261125164113", parts[1]);
            Assert.Equal("abc123", parts[2]);

            string[] broken = KC_App_Info.Split_Version("0.1.0");
            Assert.Equal("解析失败", broken[0]);
            Assert.Equal("解析失败", broken[1]);
            Assert.Equal("解析失败", broken[2]);
        }
        /// <summary>
        /// 编译时间格式化——14 位数字转年月日时分秒，格式不符原样返回。
        /// </summary>
        [Fact]
        public void Format_Build_Time_Should_Render_Or_Pass_Through()
        {
            Assert.Equal("2026年11月25日16:41:13", KC_App_Info.Format_Build_Time("20261125164113"));
            Assert.Equal("解析失败", KC_App_Info.Format_Build_Time("解析失败"));
            Assert.Equal("2026", KC_App_Info.Format_Build_Time("2026"));
        }
    }
}
