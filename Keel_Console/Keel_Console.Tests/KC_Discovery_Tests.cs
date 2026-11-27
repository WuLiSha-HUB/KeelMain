using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 发现层冒烟——卡解析、按本机进程判活、判死卡清理。
    /// 测试在真实观测目录写临时卡并清理；判活用测试进程自身（真进程）与伪造 pid 两侧对照。
    /// </summary>
    public class KC_Discovery_Tests
    {
        /// <summary>
        /// 卡解析——键值齐全时逐字段读出。
        /// </summary>
        [Fact]
        public void Card_Parse_Should_Read_Fields()
        {
            string text = "#Keel\nProtocol:0.15\nKind:Obs_Card\n#Card\nPid:1234\nProcess_Name:demo\nStart_Time_Ms:100\nPipe_Name:keel_obs_1234_1\n";
            KC_Instance_Card? card = KC_Instance_Card.Parse(text);
            Assert.NotNull(card);
            Assert.Equal(1234, card!.Pid);
            Assert.Equal("demo", card.Process_Name);
            Assert.Equal(100L, card.Start_Time_Ms);
            Assert.Equal("keel_obs_1234_1", card.Pipe_Name);
        }

        /// <summary>
        /// 卡解析——缺 Pid 视为无效。
        /// </summary>
        [Fact]
        public void Card_Parse_Without_Pid_Should_Return_Null()
        {
            KC_Instance_Card? card = KC_Instance_Card.Parse("Process_Name:demo\n");
            Assert.Null(card);
        }

        /// <summary>
        /// 判活——本进程（pid + 真实启动时刻）判活；同 pid 但启动时刻对不上判死（防进程 ID 复用）。
        /// </summary>
        [Fact]
        public void Is_Process_Alive_Should_Match_Pid_And_Start_Time()
        {
            Process current = Process.GetCurrentProcess();
            long start_ms = new DateTimeOffset(current.StartTime).ToUnixTimeMilliseconds();

            KC_Instance_Card alive = new KC_Instance_Card();
            alive.Pid = current.Id;
            alive.Start_Time_Ms = start_ms;
            Assert.True(KC_Discovery.Is_Process_Alive(alive));

            KC_Instance_Card reused = new KC_Instance_Card();
            reused.Pid = current.Id;
            reused.Start_Time_Ms = start_ms - 3600000;
            Assert.False(KC_Discovery.Is_Process_Alive(reused));
        }

        /// <summary>
        /// 扫描——活卡（本进程）入列表，死卡（不存在的 pid）不进列表且文件被删。
        /// </summary>
        [Fact]
        public void Scan_Should_Keep_Alive_And_Remove_Dead()
        {
            KC_Discovery discovery = new KC_Discovery();
            Directory.CreateDirectory(discovery.Dir);
            Process current = Process.GetCurrentProcess();
            long start_ms = new DateTimeOffset(current.StartTime).ToUnixTimeMilliseconds();
            string alive_path = Path.Combine(discovery.Dir, current.Id.ToString() + "_1.card");
            string dead_path = Path.Combine(discovery.Dir, "999999_1.card");
            File.WriteAllText(alive_path, "#Keel\nProtocol:0.15\nKind:Obs_Card\n#Card\nPid:" + current.Id.ToString() + "\nStart_Time_Ms:" + start_ms.ToString() + "\nPipe_Name:keel_obs_probe_1\n");
            File.WriteAllText(dead_path, "#Keel\nProtocol:0.15\nKind:Obs_Card\n#Card\nPid:999999\nStart_Time_Ms:1\nPipe_Name:keel_obs_999999_1\n");
            try
            {
                List<KC_Instance_Card> cards = discovery.Scan();
                bool has_alive = false;
                bool has_dead = false;
                for (int i = 0; i < cards.Count; i = i + 1)
                {
                    if (cards[i].Pid == current.Id)
                    {
                        has_alive = true;
                    }
                    if (cards[i].Pid == 999999)
                    {
                        has_dead = true;
                    }
                }
                Assert.True(has_alive);
                Assert.False(has_dead);
                Assert.False(File.Exists(dead_path));
                Assert.True(File.Exists(alive_path));
                Assert.Equal(0, discovery.Remove_Failed_Count);
            }
            finally
            {
                File.Delete(alive_path);
                File.Delete(dead_path);
            }
        }
    }
}
