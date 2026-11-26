using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 通道客户端冒烟——起一个假服务端（本进程内），验证请求-应答与哨兵分块。
    /// </summary>
    public class KC_Channel_Tests
    {
        /// <summary>
        /// 假服务端——接一次连接，回一条固定正文 + 哨兵。
        /// </summary>
        private sealed class Fake_Server
        {
            /// <summary>管道名。</summary>
            public string Pipe_Name = string.Empty;

            /// <summary>应答正文（不含量词行）。</summary>
            public string Response_Body = string.Empty;

            /// <summary>收到的命令原文。</summary>
            public string Received_Command = string.Empty;

            /// <summary>服务循环——等连接、读命令、写正文 + 哨兵。</summary>
            public void Serve()
            {
                UTF8Encoding encoding = new UTF8Encoding(false);
                using (NamedPipeServerStream pipe = new NamedPipeServerStream(Pipe_Name, PipeDirection.InOut, 1))
                {
                    pipe.WaitForConnection();
                    using (StreamReader reader = new StreamReader(pipe, encoding))
                    using (StreamWriter writer = new StreamWriter(pipe, encoding))
                    {
                        writer.NewLine = "\n";
                        writer.AutoFlush = true;
                        string? command = reader.ReadLine();
                        Received_Command = command ?? string.Empty;
                        writer.Write(Response_Body);
                        writer.Write("\n");
                        writer.Write("#End");
                        writer.Write("\n");
                    }
                }
            }
        }

        /// <summary>
        /// 发命令收块——正文被读到、哨兵被剥掉、命令被服务端收到。
        /// </summary>
        [Fact]
        public void Send_Should_Read_Response_Block()
        {
            Fake_Server server = new Fake_Server();
            server.Pipe_Name = "kc_test_" + Guid.NewGuid().ToString("N");
            server.Response_Body = "#Keel\nProtocol:0.10\nKind:Core_Info\n#Core\nRun_State:Running";
            Thread thread = new Thread(new ThreadStart(server.Serve));
            thread.IsBackground = true;
            thread.Start();

            string block = KC_Channel_Client.Send(server.Pipe_Name, KC_Channel_Client.Command_Pull_Core, 2000);
            thread.Join(2000);

            Assert.Equal("Command:Pull_Core", server.Received_Command);
            Assert.Contains("#Core", block);
            Assert.Contains("Run_State:Running", block);
            Assert.DoesNotContain("#End", block);
        }

        /// <summary>
        /// 日志段解析——准入判据 = Key 为条目序号；版本头与其它 KV 行一律滤掉。
        /// </summary>
        [Fact]
        public void Parse_Log_Entries_Should_Keep_Entry_Lines_Only()
        {
            string body = "#Keel\nProtocol:0.10\nKind:Response\n#Log\nEntry_Count:2\n"
                + "1:INFO|17_20_09.559|Keel_Core|内核启动\n"
                + "2:WARN|17_20_10.000|K_Log|落盘异常汇总\n";
            List<string> into = new List<string>();
            int added = KC_Channel_Client.Parse_Log_Entries(body, into);
            Assert.Equal(2, added);
            Assert.Equal(2, into.Count);
            Assert.StartsWith("1:INFO|", into[0]);
            Assert.StartsWith("2:WARN|", into[1]);
        }
    }
}
