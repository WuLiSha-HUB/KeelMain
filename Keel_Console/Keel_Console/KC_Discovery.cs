using System;
using System.Collections.Generic;
using System.IO;

namespace Keel_Console
{
    /// <summary>
    /// 发现层客户端——扫观测目录读实例卡，按心跳判活。
    /// </summary>
    internal sealed class KC_Discovery
    {
        /// <summary>
        /// 心跳判死阈值（毫秒）——超过即视为已死（进程被强杀时卡残留）。
        /// </summary>
        private const long Dead_Threshold_Ms = 3000;

        /// <summary>
        /// 观测目录主根名。
        /// </summary>
        private const string Root_Name = "KeelGames";

        /// <summary>
        /// 观测目录名。
        /// </summary>
        private const string Obs_Dir_Name = "keel_obs";

        /// <summary>
        /// 观测目录绝对路径。
        /// </summary>
        private readonly string _dir;

        /// <summary>
        /// 构造发现器——解析观测目录路径（目录不存在时不报错，Scan 返回空）。
        /// </summary>
        public KC_Discovery()
        {
            string base_dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _dir = Path.Combine(base_dir, Root_Name, Obs_Dir_Name);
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
        /// 扫目录——返回当前活的实例（心跳未超阈值），按进程 ID 升序。
        /// </summary>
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
                if (now - card.Heartbeat_Ms > Dead_Threshold_Ms)
                {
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
    }
}
