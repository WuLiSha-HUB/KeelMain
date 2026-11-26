using System;
using System.Collections.Generic;
using System.IO;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 发现层冒烟——卡解析、扫描判活、过期跳过。
    /// 测试会在真实观测目录写临时卡并清理。
    /// </summary>
    public class KC_Discovery_Tests
    {
        /// <summary>
        /// 卡解析——键值齐全时逐字段读出。
        /// </summary>
        [Fact]
        public void Card_Parse_Should_Read_Fields()
        {
            string text = "#Keel\nProtocol:0.10\nKind:Obs_Card\n#Card\nPid:1234\nProcess_Name:demo\nStart_Time_Ms:100\nPipe_Name:keel_obs_1234_1\nHeartbeat_Ms:200\n";
            KC_Instance_Card? card = KC_Instance_Card.Parse(text);
            Assert.NotNull(card);
            Assert.Equal(1234, card!.Pid);
            Assert.Equal("demo", card.Process_Name);
            Assert.Equal(100L, card.Start_Time_Ms);
            Assert.Equal("keel_obs_1234_1", card.Pipe_Name);
            Assert.Equal(200L, card.Heartbeat_Ms);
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
        /// 扫描——活卡（心跳新鲜）出现在列表，死卡（心跳过期）被跳过。
        /// </summary>
        [Fact]
        public void Scan_Should_Keep_Live_And_Skip_Dead()
        {
            KC_Discovery discovery = new KC_Discovery();
            Directory.CreateDirectory(discovery.Dir);
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string live_path = Path.Combine(discovery.Dir, "999001_1.card");
            string dead_path = Path.Combine(discovery.Dir, "999002_1.card");
            File.WriteAllText(live_path, "#Keel\nProtocol:0.10\nKind:Obs_Card\n#Card\nPid:999001\nPipe_Name:keel_obs_999001_1\nHeartbeat_Ms:" + now.ToString() + "\n");
            File.WriteAllText(dead_path, "#Keel\nProtocol:0.10\nKind:Obs_Card\n#Card\nPid:999002\nPipe_Name:keel_obs_999002_1\nHeartbeat_Ms:1\n");
            try
            {
                List<KC_Instance_Card> cards = discovery.Scan();
                bool has_live = false;
                bool has_dead = false;
                for (int i = 0; i < cards.Count; i = i + 1)
                {
                    if (cards[i].Pid == 999001)
                    {
                        has_live = true;
                    }
                    if (cards[i].Pid == 999002)
                    {
                        has_dead = true;
                    }
                }
                Assert.True(has_live);
                Assert.False(has_dead);
            }
            finally
            {
                File.Delete(live_path);
                File.Delete(dead_path);
            }
        }
        /// <summary>
        /// 清理——心跳超清理阈值的残留卡被删除；死但未超阈值的卡保留文件（仅不进列表）。
        /// </summary>
        [Fact]
        public void Scan_Should_Remove_Stale_Card_Past_Clean_Threshold()
        {
            KC_Discovery discovery = new KC_Discovery();
            Directory.CreateDirectory(discovery.Dir);
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string stale_path = Path.Combine(discovery.Dir, "999003_1.card");
            string dead_path = Path.Combine(discovery.Dir, "999004_1.card");
            File.WriteAllText(stale_path, "#Keel\nProtocol:0.10\nKind:Obs_Card\n#Card\nPid:999003\nPipe_Name:keel_obs_999003_1\nHeartbeat_Ms:" + (now - 60000).ToString() + "\n");
            File.WriteAllText(dead_path, "#Keel\nProtocol:0.10\nKind:Obs_Card\n#Card\nPid:999004\nPipe_Name:keel_obs_999004_1\nHeartbeat_Ms:" + (now - 5000).ToString() + "\n");
            try
            {
                discovery.Scan();
                Assert.False(File.Exists(stale_path));
                Assert.True(File.Exists(dead_path));
                Assert.Equal(0, discovery.Remove_Failed_Count);
            }
            finally
            {
                File.Delete(stale_path);
                File.Delete(dead_path);
            }
        }
    }
}
