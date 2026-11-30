using System;
using System.IO;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 观测发现层冒烟——实例卡发布、字段内容、注销删卡、接入关不发布。
    /// </summary>
    public class Discovery_Smoke_Tests
    {
        /// <summary>
        /// 登记与注销——卡随 Start 出现、随 Dispose 消失。
        /// </summary>
        [Fact]
        public void Registry_Should_Publish_Then_Remove_Card()
        {
            Keel_Tree.I_Log log = new Log_Fake();
            File_IO_Fake io = new File_IO_Fake();
            Observation_Registry registry = new Observation_Registry(log, io);
            string path = registry.Card_Path;
            Assert.False(io.Exists(path));

            registry.Start();
            Assert.True(io.Exists(path));
            string text = io.Read_Text(path);
            Assert.Contains("Kind:Obs_Card", text);
            Assert.Contains("Pid:", text);
            Assert.Contains("Process_Name:", text);
            Assert.Contains("Start_Time_Ms:", text);
            Assert.Contains("Pipe_Name:keel_obs_", text);
            Assert.DoesNotContain("Heartbeat_Ms:", text);

            registry.Dispose();
            Assert.False(io.Exists(path));
        }

        /// <summary>
        /// 卡覆盖写——同名残留卡可被新实例覆盖（进程 ID 复用时不再写失败）。
        /// </summary>
        [Fact]
        public void Registry_Should_Overwrite_Existing_Card()
        {
            Keel_Tree.I_Log log = new Log_Fake();
            File_IO_Fake io = new File_IO_Fake();
            Observation_Registry registry = new Observation_Registry(log, io);
            string path = registry.Card_Path;
            io.Write_Text(path, "#Keel\nProtocol:0.15\nKind:Obs_Card\n#Card\nPid:1\n");

            registry.Start();
            string text = io.Read_Text(path);
            Assert.Contains("Process_Name:", text);
            Assert.Contains("Pipe_Name:keel_obs_", text);

            registry.Dispose();
        }

        /// <summary>
        /// 接入开——内核构造即发布卡，Dispose 后删除（卡经 I_File_IO 落盘，替身可验）。
        /// </summary>
        [Fact]
        public void Core_With_Observation_Should_Publish_Card()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), io);
            Observation_Registry? registry = core.Observation.Registry;
            Assert.NotNull(registry);
            Assert.Contains("keel_obs", registry!.Card_Path);
            Assert.True(io.Exists(registry.Card_Path));

            core.Dispose();
            Assert.False(io.Exists(registry.Card_Path));
        }

        /// <summary>
        /// 接入关——不发布卡。
        /// </summary>
        [Fact]
        public void Core_Without_Observation_Should_Not_Publish_Card()
        {
            K_Core core = new K_Core(false, new Test_Boot_State(), Core_Start.New_Game("test_seed"));
            Assert.Null(core.Observation.Registry);
            core.Dispose();
        }
    }
}
