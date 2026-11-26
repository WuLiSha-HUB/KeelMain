using System;
using System.Collections.Generic;
using System.IO;

namespace Keel_Console
{
    /// <summary>发现层客户端——扫观测目录读实例卡，按心跳判活；对久无心跳的残留卡（进程被强杀 / 崩溃所留）做清理。</summary>
    internal sealed class KC_Discovery
    {
        /// <summary>
        /// 心跳判死阈值（毫秒）——超过即视为已死（进程被强杀时卡残留）。
        /// </summary>
        private const long Dead_Threshold_Ms = 3000;
        /// <summary>
        /// 陈旧卡清理阈值（毫秒）——远超判死阈值：连续这么久无心跳即视为残留，删卡腾位。
        /// 取 30 倍心跳间隔；误删可自愈（内核若仍活着，下一跳即重建卡）。
        /// </summary>
        private const long Remove_Threshold_Ms = 30000;

        /// <summary>
        /// 观测目录绝对路径。
        /// </summary>
        private readonly string _dir;

        /// <summary>
        /// 构造发现器——解析观测目录路径（目录不存在时不报错，Scan 返回空）。
        /// </summary>
        public KC_Discovery()
        {
            _dir = KC_Paths.Obs_Dir;
        }

        /// <summary>
        /// 观测目录绝对路径。
        /// </summary>
        public string Dir
        {
            get
            {
                return _dir;
            }
        }

        /// <summary>扫目录——返回当前活的实例（心跳未超判死阈值），按进程 ID 升序；心跳超清理阈值的残留卡在同轮删除（删除失败只计数，幂等重试）。</summary>
        /// <returns>实例卡列表（可能为空）。</returns>
        public List<KC_Instance_Card> Scan()
        {
            List<KC_Instance_Card> result = new List<KC_Instance_Card>();
            if (Directory.Exists(_dir) == false)
            {
                return result;
            }
            string[] files = Directory.GetFiles(_dir, "*.card");
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            for (int i = 0; i < files.Length; i = i + 1)
            {
                KC_Instance_Card? card = Read_Card(files[i]);
                if (card == null)
                {
                    continue;
                }
                long idle_ms = now - card.Heartbeat_Ms;
                if (idle_ms > Dead_Threshold_Ms)
                {
                    if (idle_ms > Remove_Threshold_Ms)
                    {
                        Try_Remove_Stale_Card(files[i]);
                    }
                    continue;
                }
                result.Add(card);
            }
            result.Sort(Compare_Card);
            return result;
        }

        /// <summary>
        /// 读一张卡——读失败或解析失败返回 null（调用方跳过）。
        /// </summary>
        /// <param name="path">卡文件路径。</param>
        /// <returns>实例卡；不可用时 null。</returns>
        private static KC_Instance_Card? Read_Card(string path)
        {
            try
            {
                return KC_Instance_Card.Parse(File.ReadAllText(path));
            }
            catch (IOException)
            {
                return null;
            }
        }

        /// <summary>
        /// 按进程 ID 升序比较。
        /// </summary>
        /// <param name="a">左卡。</param>
        /// <param name="b">右卡。</param>
        /// <returns>比较结果。</returns>
        private static int Compare_Card(KC_Instance_Card a, KC_Instance_Card b)
        {
            return a.Pid.CompareTo(b.Pid);
        }
        /// <summary>
        /// 陈旧卡删除失败累计次数——权限或占用所致；下一轮扫描会重试（幂等）。
        /// </summary>
        private int _remove_failed_count;
        /// <summary>
        /// 陈旧卡删除失败累计次数——供自信息与测试观测，零表示清理链无恙。
        /// </summary>
        public int Remove_Failed_Count
        {
            get
            {
                return _remove_failed_count;
            }
        }
        /// <summary>
        /// 删除陈旧卡文件——失败只计数不抛出：删除是幂等动作，内核若仍活着下一跳会重建卡，
        /// 竞态（正被重写 / 已被他方删除）属正常路径。
        /// </summary>
        /// <param name="path">卡文件路径。</param>
        private void Try_Remove_Stale_Card(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                _remove_failed_count = _remove_failed_count + 1;
            }
            catch (UnauthorizedAccessException)
            {
                _remove_failed_count = _remove_failed_count + 1;
            }
        }
    }
}
