using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// Keel_Console 入口——无参进 GUI 观测台，带参走 CLI（拉日志 / 拉观测输出）。
    /// </summary>
    internal static class Keel_Console_App
    {
        /// <summary>
        /// 附加到父进程控制台——WinExe 下让 CLI 输出可见。
        /// </summary>
        /// <param name="process_id">-1 表示父进程。</param>
        /// <returns>成功返回 true。</returns>
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int process_id);

        /// <summary>
        /// 程序入口——无参 GUI，有参 CLI。
        /// </summary>
        /// <param name="args">命令行参数。</param>
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                Run_Cli(args);
                return;
            }
            ApplicationConfiguration.Initialize();
            Application.Run(new KC_Main_Window());
        }

        /// <summary>
        /// CLI 分流——list / info / log，其余打帮助。
        /// </summary>
        /// <param name="args">参数。</param>
        private static void Run_Cli(string[] args)
        {
            AttachConsole(-1);
            string command = args[0];
            if (string.Equals(command, "list", StringComparison.Ordinal) == true)
            {
                Print_List();
            }
            else if (string.Equals(command, "info", StringComparison.Ordinal) == true && args.Length > 1)
            {
                Print_Pull(args[1], KC_Channel_Client.Command_Pull_Core);
            }
            else if (string.Equals(command, "log", StringComparison.Ordinal) == true && args.Length > 1)
            {
                Print_Pull(args[1], KC_Channel_Client.Command_Pull_Logs);
            }
            else
            {
                Print_Help();
            }
        }

        /// <summary>
        /// 列出活实例。
        /// </summary>
        private static void Print_List()
        {
            KC_Discovery discovery = new KC_Discovery();
            Console.WriteLine("观测目录：" + discovery.Dir);
            List<KC_Instance_Card> cards = discovery.Scan();
            for (int i = 0; i < cards.Count; i = i + 1)
            {
                KC_Instance_Card card = cards[i];
                Console.WriteLine("Pid=" + card.Pid.ToString(CultureInfo.InvariantCulture)
                    + " | " + card.Process_Name + " | " + card.Pipe_Name);
            }
            if (cards.Count == 0)
            {
                Console.WriteLine("（无活实例）");
            }
        }

        /// <summary>
        /// 按 Pid 找实例并拉一条内容。
        /// </summary>
        /// <param name="pid_text">进程 ID 文本。</param>
        /// <param name="command">命令原文。</param>
        private static void Print_Pull(string pid_text, string command)
        {
            int pid;
            if (int.TryParse(pid_text, NumberStyles.Integer, CultureInfo.InvariantCulture, out pid) == false)
            {
                Console.WriteLine("无效 Pid：" + pid_text);
                return;
            }
            KC_Discovery discovery = new KC_Discovery();
            List<KC_Instance_Card> cards = discovery.Scan();
            KC_Instance_Card? target = null;
            for (int i = 0; i < cards.Count; i = i + 1)
            {
                if (cards[i].Pid == pid)
                {
                    target = cards[i];
                }
            }
            if (target == null)
            {
                Console.WriteLine("未找到实例：" + pid_text);
                return;
            }
            try
            {
                Console.Write(KC_Channel_Client.Send(target.Pipe_Name, command, 2000));
            }
            catch (IOException ex)
            {
                Console.WriteLine("连接失败：" + ex.Message);
            }
        }

        /// <summary>
        /// 打用法。
        /// </summary>
        private static void Print_Help()
        {
            Console.WriteLine("Keel Console 用法：");
            Console.WriteLine("  Keel_Console.exe                启动观测台 GUI");
            Console.WriteLine("  Keel_Console.exe list           列出活实例");
            Console.WriteLine("  Keel_Console.exe info <pid>     拉内核参数快照");
            Console.WriteLine("  Keel_Console.exe log <pid>      拉日志缓冲");
        }
    }
}
