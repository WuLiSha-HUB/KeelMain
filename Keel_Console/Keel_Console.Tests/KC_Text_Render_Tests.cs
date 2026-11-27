using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 渲染器测试——规范串转人类友好文本：版本头折叠 / 标题转段落头 / KV 转全角冒号 / 日志条目拆分对齐。
    /// </summary>
    public class KC_Text_Render_Tests
    {
        /// <summary>
        /// Info 串——版本头折叠为一行元信息，标题转段落头，KV 转全角冒号并缩进。
        /// </summary>
        [Fact]
        public void Render_Info_Should_Fold_Version_Head_And_Split_Sections()
        {
            string text = "#Keel\nProtocol:0.10\nKind:Core_Info\n#Core\nRun_State:Running\nFrame_Index:9\n";
            string rendered = KC_Text_Render.Render_Info(text);
            Assert.Contains("〔 Protocol 0.10 · Kind Core_Info 〕", rendered);
            Assert.Contains("—— Core ——", rendered);
            Assert.Contains("  Run_State：Running", rendered);
            Assert.DoesNotContain("#Keel", rendered);
            Assert.DoesNotContain("Protocol:0.10", rendered);
        }

        /// <summary>
        /// 日志条目行——拆为「[级别] 帧号 时间 来源：内容」，内容段的额外分隔符保留。
        /// </summary>
        [Fact]
        public void Render_Log_Line_Should_Split_Entry()
        {
            string line = "1:INFO|15|16_53_37.571|Keel_Core|内核启动 ｜ seed=host_demo";
            string rendered = KC_Text_Render.Render_Log_Line(line);
            Assert.StartsWith("[INFO] 帧15 16_53_37.571 Keel_Core", rendered);
            Assert.EndsWith("：内核启动 ｜ seed=host_demo", rendered);
        }

        /// <summary>
        /// 帧外条目——帧号段为空时省去帧号，其余照常拆分。
        /// </summary>
        [Fact]
        public void Render_Log_Line_Should_Keep_Entry_Without_Frame()
        {
            string line = "2:WARN||16_53_40.100|K_Log|落盘异常汇总 ｜ 失败=0";
            string rendered = KC_Text_Render.Render_Log_Line(line);
            Assert.StartsWith("[WARN] 16_53_40.100 K_Log", rendered);
            Assert.DoesNotContain("帧", rendered);
        }

        /// <summary>
        /// 非条目行——原样返回，不误伤标题行与其他文本。
        /// </summary>
        [Fact]
        public void Render_Log_Line_Should_Keep_Non_Entry()
        {
            string line = "这是一行不是条目的文本";
            Assert.Equal(line, KC_Text_Render.Render_Log_Line(line));
        }

        /// <summary>
        /// 空输入——渲染为空串。
        /// </summary>
        [Fact]
        public void Render_Info_Empty_Should_Return_Empty()
        {
            Assert.Equal(string.Empty, KC_Text_Render.Render_Info(string.Empty));
            Assert.Equal(string.Empty, KC_Text_Render.Render_Log(string.Empty));
        }
    }
}
