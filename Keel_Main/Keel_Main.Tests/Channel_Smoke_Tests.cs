using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 观测通道冒烟——命名管道服务端:三串拉取、debug 切换、日志拉取。
    /// 客户端连本机管道，会话式请求-应答（响应以 #End 哨兵行结束）。
    /// </summary>
    public class Channel_Smoke_Tests
    {
        /// <summary>
        /// 拉内核参数快照——响应含 Core 段。
        /// </summary>
        [Fact]
        public void Channel_Should_Answer_Pull_Core()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            try
            {
                string block = Send(core, "Command:Pull_Core");
                Assert.Contains("#Core", block);
                Assert.Contains("Run_State:Running", block);
            }
            finally
            {
                core.Dispose();
            }
        }

        /// <summary>
        /// 切 debug ——Set_Debug 1 后状态显示 Debug:True。
        /// </summary>
        [Fact]
        public void Channel_Should_Toggle_Debug()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            try
            {
                Assert.Contains("OK", Send(core, "Command:Set_Debug|1"));
                Assert.Contains("Debug:true", Send(core, "Command:Get_Status"));
            }
            finally
            {
                core.Dispose();
            }
        }

        /// <summary>
        /// 拉日志——无告警时为空块，但仍以哨兵结束（通道可达）。
        /// </summary>
        [Fact]
        public void Channel_Should_Answer_Pull_Logs()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            try
            {
                string block = Send(core, "Command:Pull_Logs");
                Assert.NotNull(block);
            }
            finally
            {
                core.Dispose();
            }
        }

        /// <summary>
        /// 发一条命令并收一块响应——每命令单独开连接，避免会话状态残留。
        /// </summary>
        /// <param name="core">目标内核。</param>
        /// <param name="command">命令原文。</param>
        /// <returns>响应块正文（不含哨兵行）。</returns>
        private static string Send(K_Core core, string command)
        {
            string pipe_name = core.Observation.Registry!.Pipe_Name;
            UTF8Encoding encoding = new UTF8Encoding(false);
            using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipe_name, PipeDirection.InOut))
            {
                client.Connect(2000);
                using (StreamReader reader = new StreamReader(client, encoding))
                using (StreamWriter writer = new StreamWriter(client, encoding))
                {
                    writer.NewLine = "\n";
                    writer.AutoFlush = true;
                    writer.WriteLine(command);
                    return Read_Block(reader);
                }
            }
        }

        /// <summary>
        /// 读一块响应——直到哨兵行。
        /// </summary>
        /// <param name="reader">会话读取器。</param>
        /// <returns>块正文。</returns>
        private static string Read_Block(StreamReader reader)
        {
            StringBuilder builder = new StringBuilder();
            while (true)
            {
                string? line = reader.ReadLine();
                if (line == null)
                {
                    break;
                }
                if (string.Equals(line, "#End", StringComparison.Ordinal) == true)
                {
                    break;
                }
                builder.Append(line);
                builder.Append("\n");
            }
            return builder.ToString();
        }
        /// <summary>
        /// 退场宽限期内通道仍可应答——Dispose 在后台线程执行，其间发 Pull_Logs 应收到排空前写入的最后一条。
        /// </summary>
        [Fact]
        public void Channel_Should_Answer_During_Shutdown_Grace()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Log.Log_Write(Log_Levels.Log_Level_Info, "Grace_Test", "tail_marker");
            string pipe_name = core.Observation.Registry!.Pipe_Name;

            Thread disposer = new Thread(Dispose_Core);
            disposer.Start(core);
            Thread.Sleep(400);

            UTF8Encoding encoding = new UTF8Encoding(false);
            using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipe_name, PipeDirection.InOut))
            {
                client.Connect(2000);
                using (StreamReader reader = new StreamReader(client, encoding))
                using (StreamWriter writer = new StreamWriter(client, encoding))
                {
                    writer.NewLine = "\n";
                    writer.AutoFlush = true;
                    writer.WriteLine("Command:Pull_Logs");
                    string block = Read_Block(reader);
                    Assert.Contains("tail_marker", block);
                }
            }
            disposer.Join();
        }
        /// <summary>
        /// 接入关时无观察面可等——Dispose 立即返回，不耗宽限期。
        /// </summary>
        [Fact]
        public void Dispose_Should_Not_Wait_When_Observation_Off()
        {
            K_Core core = new K_Core(false, new Test_Boot_State(), Core_Start.New_Game("test_seed"));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            Stopwatch watch = Stopwatch.StartNew();
            core.Dispose();
            watch.Stop();
            Assert.True(watch.ElapsedMilliseconds < 1000);
        }
        /// <summary>
        /// 后台执行内核销毁——供宽限期用例在 Dispose 进行中发请求。
        /// </summary>
        /// <param name="state">目标内核。</param>
        private static void Dispose_Core(object? state)
        {
            K_Core core = (K_Core)state!;
            core.Dispose();
        }
    }
}
