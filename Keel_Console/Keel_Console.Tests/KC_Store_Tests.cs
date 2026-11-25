using System;
using System.Collections.Generic;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 会话表——实例 ID 分配与身份匹配、活动在前已死在后排序。
    /// </summary>
    public class KC_Store_Tests
    {
        /// <summary>
        /// 造一张实例卡。
        /// </summary>
        /// <param name="pid">进程 ID。</param>
        /// <param name="pipe">通道名。</param>
        /// <param name="start_ms">启动时刻（Unix 毫秒）。</param>
        /// <param name="heartbeat_ms">心跳时刻（Unix 毫秒）。</param>
        /// <returns>实例卡。</returns>
        private static KC_Instance_Card Make_Card(int pid, string pipe, long start_ms, long heartbeat_ms)
        {
            KC_Instance_Card card = new KC_Instance_Card();
            card.Pid = pid;
            card.Process_Name = "demo";
            card.Pipe_Name = pipe;
            card.Start_Time_Ms = start_ms;
            card.Heartbeat_Ms = heartbeat_ms;
            return card;
        }

        /// <summary>
        /// 身份匹配——同一通道同一启动时刻重复上报只算一个实例，ID 从 0 起递增。
        /// </summary>
        [Fact]
        public void Sync_Should_Assign_Id_And_Keep_Identity()
        {
            KC_Session_Store store = new KC_Session_Store();

            List<KC_Instance_Card> first = new List<KC_Instance_Card>();
            first.Add(Make_Card(100, "pipe_a", 10, 100));
            store.Sync_Cards(first);
            store.Sync_Cards(first);

            Assert.Single(store.Get_Sessions());
            Assert.NotNull(store.Get_Session(0));

            List<KC_Instance_Card> second = new List<KC_Instance_Card>();
            second.Add(Make_Card(100, "pipe_a", 10, 200));
            second.Add(Make_Card(200, "pipe_b", 20, 200));
            store.Sync_Cards(second);

            Assert.Equal(2, store.Get_Sessions().Count);
            Assert.NotNull(store.Get_Session(0));
            Assert.NotNull(store.Get_Session(1));
        }

        /// <summary>
        /// 排序——活动实例在前，已死的在后（按最后心跳升序）。
        /// </summary>
        [Fact]
        public void Sessions_Should_Sort_Alive_First_Then_Dead()
        {
            KC_Session_Store store = new KC_Session_Store();

            List<KC_Instance_Card> both = new List<KC_Instance_Card>();
            both.Add(Make_Card(101, "pipe_a", 10, 100));
            both.Add(Make_Card(102, "pipe_b", 20, 200));
            store.Sync_Cards(both);

            List<KC_Instance_Card> only_first = new List<KC_Instance_Card>();
            only_first.Add(Make_Card(101, "pipe_a", 10, 300));
            store.Sync_Cards(only_first);

            List<KC_Instance_Session> sessions = store.Get_Sessions();
            Assert.Equal(2, sessions.Count);
            Assert.True(sessions[0].Online);
            Assert.Equal(0, sessions[0].Instance_Id);
            Assert.False(sessions[1].Online);
            Assert.Equal(1, sessions[1].Instance_Id);
        }
    }
}
