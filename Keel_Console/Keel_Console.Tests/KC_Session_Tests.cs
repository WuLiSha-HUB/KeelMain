using System;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 会话缓存——日志增量追加、上限截头、无新增短路。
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
        /// 增量追加——两次拉取各给一段增量，顺序累积不重复。
        /// </summary>
        [Fact]
        public void Logs_Merge_Should_Append_Only_New_Lines()
        {
            KC_Instance_Session session = new KC_Instance_Session(0, Make_Card(11), 0);
            session.Set_Logs_OK("1:INFO|10_00_00.000|T|a\n2:INFO|10_00_00.001|T|b\n", 100, 0);
            session.Set_Logs_OK("3:INFO|10_00_00.002|T|c\n", 100, 0);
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
            session.Set_Logs_OK("1:INFO|10_00_00.000|T|1\n2:INFO|10_00_00.001|T|2\n3:INFO|10_00_00.002|T|3\n4:INFO|10_00_00.003|T|4\n5:INFO|10_00_00.004|T|5\n", 3, 0);
            Assert.Equal(3, session.Log_Line_Count);
            Assert.Equal(2, session.Lost_Log_Count);
        }

        /// <summary>
        /// 无新增——服务端回空条目（Entry_Count 为 0）时缓存不动、不报错。
        /// </summary>
        [Fact]
        public void Logs_Pull_Should_Keep_Cache_On_No_New()
        {
            KC_Instance_Session session = new KC_Instance_Session(0, Make_Card(13), 0);
            session.Set_Logs_OK("1:INFO|10_00_00.000|T|a\n2:INFO|10_00_00.001|T|b\n", 100, 0);
            session.Set_Logs_OK("#Log\nEntry_Count:0\n", 100, 0);
            Assert.Equal(string.Empty, session.Last_Error);
            Assert.Equal(2, session.Log_Line_Count);
        }
    }
}
