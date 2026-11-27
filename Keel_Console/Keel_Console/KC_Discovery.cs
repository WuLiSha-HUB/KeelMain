using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Keel_Console
{
    /// <summary>
    /// 发现层客户端——扫观测目录读实例卡，按**本机进程表**判活（同机同用户，不做远端假设）：
    /// 卡里的 Pid 在本机不存在、或进程启动时刻与卡记录不符（进程 ID 被复用），即判死并删卡。
    /// 卡由内核启动时写一次，正常退出自行删除；残留卡（进程被强杀 / 崩溃所留）由此清掉。
    /// </summary>
    internal sealed class KC_Discovery
    {
        /// <summary>
        /// 进程启动时刻比对容差（毫秒）——两侧读取精度差异内的抖动不判死。
        /// </summary>
        private const long Start_Time_Tolerance_Ms = 2000;

        /// <summary>
        /// 观测目录绝对路径。
        /// </summary>
        private readonly string _dir;

        /// <summary>
        /// 陈旧卡删除失败累计次数——权限或占用所致；下一轮扫描会重试（幂等）。
        /// </summary>
        private int _remove_failed_count;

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

        /// <summary>扫目录——返回本机仍存活的实例（进程在且启动时刻吻合），按进程 ID 升序；判死的卡在同轮删除（删除失败只计数，幂等重试）。</summary>
        /// <returns>实例卡列表（可能为空）。</returns>
        public List<KC_Instance_Card> Scan()
        {
            List<KC_Instance_Card> result = new List<KC_Instance_Card>();
            if (Directory.Exists(_dir) == false)
            {
                return result;
            }
            string[] files = Directory.GetFiles(_dir, "*.card");
            for (int i = 0; i < files.Length; i = i + 1)
            {
                KC_Instance_Card? card = Read_Card(files[i]);
                if (card == null)
                {
                    continue;
                }
                if (Is_Process_Alive(card) == true)
                {
                    result.Add(card);
                }
                else
                {
                    Try_Remove_Card(files[i]);
                }
            }
            result.Sort(Compare_Card);
            return result;
        }

        /// <summary>
        /// 判活——本机存在该进程且启动时刻与卡记录吻合；进程不存在或启动时刻不符即判死。
        /// 读不到进程信息（无权限一类）保守判活——宁可留卡，不误删活实例。
        /// </summary>
        /// <param name="card">实例卡。</param>
        /// <returns>存活返回 true。</returns>
        public static bool Is_Process_Alive(KC_Instance_Card card)
        {
            try
            {
                Process process = Process.GetProcessById(card.Pid);
                long start_ms = new DateTimeOffset(process.StartTime).ToUnixTimeMilliseconds();
                long diff = start_ms - card.Start_Time_Ms;
                if (diff < 0)
                {
                    diff = -diff;
                }
                return diff <= Start_Time_Tolerance_Ms;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (Exception ex)
            {
                Trace.TraceWarning("Keel_Console ｜ 进程探测失败 ｜ pid=" + card.Pid.ToString() + " ｜ " + ex.Message);
                return true;
            }
        }

        /// <summary>
        /// 读一张卡——读失败或解析失败返回 null（调用方跳过，不删）。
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
        /// 删除判死卡文件——失败只计数不抛出：删除是幂等动作，竞态（已被他方删除）属正常路径。
        /// </summary>
        /// <param name="path">卡文件路径。</param>
        private void Try_Remove_Card(string path)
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
