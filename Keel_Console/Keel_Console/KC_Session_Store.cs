using System;
using System.Collections.Generic;

namespace Keel_Console
{
    /// <summary>
    /// 会话表——按 console 分配的实例 ID 维护缓存，供轮询泵与显示层共享。
    /// 实例消失不回收，只置离线（缓存供详情页回看）；ID 本会话内单调递增、永不复用。
    /// </summary>
    internal sealed class KC_Session_Store
    {
        /// <summary>
        /// 会话列表（活动在前、已死在后）。
        /// </summary>
        private readonly List<KC_Instance_Session> _sessions;

        /// <summary>
        /// 列表结构互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 下一个可分配的实例 ID。
        /// </summary>
        private int _next_id;

        /// <summary>
        /// 构造会话表。
        /// </summary>
        public KC_Session_Store()
        {
            _sessions = new List<KC_Instance_Session>();
            _lock = new object();
            _next_id = 0;
        }

        /// <summary>
        /// 按一次扫描结果同步会话——新实例分配 ID 建会话、已有实例刷新并置活动、未出现的置离线但保留。
        /// </summary>
        /// <param name="cards">本次扫到的活实例卡。</param>
        public void Sync_Cards(List<KC_Instance_Card> cards)
        {
            long now_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            lock (_lock)
            {
                for (int i = 0; i < _sessions.Count; i = i + 1)
                {
                    _sessions[i].Mark_Offline();
                }
                for (int i = 0; i < cards.Count; i = i + 1)
                {
                    KC_Instance_Card card = cards[i];
                    KC_Instance_Session? found = Find_ByIdentity(card);
                    if (found == null)
                    {
                        _sessions.Add(new KC_Instance_Session(_next_id, card, now_ms));
                        _next_id = _next_id + 1;
                    }
                    else
                    {
                        found.Update_Card(card);
                    }
                }
                _sessions.Sort(Compare_Session);
            }
        }

        /// <summary>
        /// 取会话快照——副本列表，供显示层遍历（含离线会话）。
        /// </summary>
        /// <returns>会话列表副本。</returns>
        public List<KC_Instance_Session> Get_Sessions()
        {
            lock (_lock)
            {
                List<KC_Instance_Session> copy = new List<KC_Instance_Session>(_sessions.Count);
                for (int i = 0; i < _sessions.Count; i = i + 1)
                {
                    copy.Add(_sessions[i]);
                }
                return copy;
            }
        }

        /// <summary>
        /// 取在线会话快照——轮询泵用。
        /// </summary>
        /// <returns>在线会话列表副本。</returns>
        public List<KC_Instance_Session> Get_Online_Sessions()
        {
            lock (_lock)
            {
                List<KC_Instance_Session> copy = new List<KC_Instance_Session>();
                for (int i = 0; i < _sessions.Count; i = i + 1)
                {
                    if (_sessions[i].Online == true)
                    {
                        copy.Add(_sessions[i]);
                    }
                }
                return copy;
            }
        }

        /// <summary>
        /// 按实例 ID 取会话——一切选择与查找都以它为准。
        /// </summary>
        /// <param name="instance_id">实例 ID；-1 表示未选择。</param>
        /// <returns>会话；不存在为 null。</returns>
        public KC_Instance_Session? Get_Session(int instance_id)
        {
            lock (_lock)
            {
                for (int i = 0; i < _sessions.Count; i = i + 1)
                {
                    if (_sessions[i].Instance_Id == instance_id)
                    {
                        return _sessions[i];
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// 统计在线会话数。
        /// </summary>
        /// <returns>在线实例数。</returns>
        public int Get_Online_Count()
        {
            lock (_lock)
            {
                int count = 0;
                for (int i = 0; i < _sessions.Count; i = i + 1)
                {
                    if (_sessions[i].Online == true)
                    {
                        count = count + 1;
                    }
                }
                return count;
            }
        }

        /// <summary>
        /// 按身份匹配会话——通道名 + 启动时刻，防进程 ID 被操作系统复用后误判为同一实例。
        /// 调用方须持有锁。
        /// </summary>
        /// <param name="card">实例卡。</param>
        /// <returns>会话；不存在为 null。</returns>
        private KC_Instance_Session? Find_ByIdentity(KC_Instance_Card card)
        {
            for (int i = 0; i < _sessions.Count; i = i + 1)
            {
                KC_Instance_Session session = _sessions[i];
                if (string.Equals(session.Pipe_Name, card.Pipe_Name, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                if (session.Start_Time_Ms != card.Start_Time_Ms)
                {
                    continue;
                }
                return session;
            }
            return null;
        }

        /// <summary>排序——活动实例在前（按实例 ID 升序），已死的在后（按实例启动时刻升序，先起的在前）；键相同时按实例 ID 兜底，保证全序（List.Sort 不稳定，键相等会让顺序每轮抖动）。</summary>
        /// <param name="a">左会话。</param>
        /// <param name="b">右会话。</param>
        /// <returns>比较结果。</returns>
        private static int Compare_Session(KC_Instance_Session a, KC_Instance_Session b)
        {
            if (a.Online != b.Online)
            {
                if (a.Online == true)
                {
                    return -1;
                }
                return 1;
            }
            if (a.Online == true)
            {
                return a.Instance_Id.CompareTo(b.Instance_Id);
            }
            int by_start_time = a.Start_Time_Ms.CompareTo(b.Start_Time_Ms);
            if (by_start_time != 0)
            {
                return by_start_time;
            }
            // 启动时刻相同时按实例 ID 兜底——比较函数必须构成全序；List.Sort 不稳定，
            // 键相等即顺序无保证，会让列表指纹每轮抖动、界面每秒重建。
            return a.Instance_Id.CompareTo(b.Instance_Id);
        }
    }
}
