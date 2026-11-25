using System;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 会话缓存——日志增量合并、上限截头、断档出声。
    /// </summary>
    public class KC_Session_Tests
    {
        /// <summary>
        /// 造一张最小实例卡。
        /// </summary>
        /// <param name="pid">进程 ID。</param>
        /// <returns>实例卡。</returns>
        private static KC_Instance_Card Make_Card(int pid)
        {
            KC_Instance_Card card = new KC_Instance_Card();
            card.Pid = pid;
            card.Process_Name = "demo";
            card.Pipe_Name = "keel_obs_" + pid.ToString() + "_1";
            return card;
        }

        /// <summary>
        /// 增量合并——续拉同一批日志只追加新增行，不重复。
        /// </summary>
        [Fact]
        public void Logs_Merge_Should_Append_Only_New_Lines()
        {
            KC_Instance_Session session = new KC_Instance_Session(0, Make_Card(11), 0);
            session.Set_Logs_OK("a\nb\n", 100, 0);
            session.Set_Logs_OK("a\nb\nc\n", 100, 0);
            Assert.Equal(3, session.Log_Line_Count);
            Assert.Equal(0, session.Lost_Log_Count);
            Assert.Equal(string.Empty, session.Last_Error);
        }

        /// <summary>
        /// 上限截头——超出上限丢最早，并计丢弃行数。
        /// </summary>
        [Fact]
        public void Logs_Merge_Should_Truncate_Head()
        {
            KC_Instance_Session session = new KC_Instance_Session(0, Make_Card(12), 0);
            session.Set_Logs_OK("1\n2\n3\n4\n5\n", 3, 0);
            Assert.Equal(3, session.Log_Line_Count);
            Assert.Equal(2, session.Lost_Log_Count);
        }

        /// <summary>
        /// 断档——上一批尾行未出现在新快照中时出声，缓存仍继续累积。
        /// </summary>
        [Fact]
        public void Logs_Merge_Should_Report_Broken_Anchor()
        {
            KC_Instance_Session session = new KC_Instance_Session(0, Make_Card(13), 0);
            session.Set_Logs_OK("a\nb\n", 100, 0);
            session.Set_Logs_OK("x\ny\n", 100, 0);
            Assert.NotEqual(string.Empty, session.Last_Error);
            Assert.Equal(4, session.Log_Line_Count);
        }
    }
}
