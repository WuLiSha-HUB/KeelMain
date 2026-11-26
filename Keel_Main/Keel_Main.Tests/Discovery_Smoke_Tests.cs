using System;
using System.IO;
using Keel_Main;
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
            Observation_Registry registry = new Observation_Registry(log);
            string path = registry.Card_Path;
            Assert.False(File.Exists(path));

            registry.Start();
            Assert.True(File.Exists(path));
            string text = File.ReadAllText(path);
            Assert.Contains("Kind:Obs_Card", text);
            Assert.Contains("Pid:", text);
            Assert.Contains("Pipe_Name:keel_obs_", text);
            Assert.Contains("Heartbeat_Ms:", text);

            registry.Dispose();
            Assert.False(File.Exists(path));
        }

        /// <summary>
        /// 接入开——内核构造即发布卡，Dispose 后删除。
        /// </summary>
        [Fact]
        public void Core_With_Observation_Should_Publish_Card()
        {
            K_Core core = new K_Core(true, new Test_Boot_State());
            string path = core.Observation.Registry!.Card_Path;
            Assert.True(File.Exists(path));

            core.Dispose();
            Assert.False(File.Exists(path));
        }

        /// <summary>
        /// 接入关——不发布卡。
        /// </summary>
        [Fact]
        public void Core_Without_Observation_Should_Not_Publish_Card()
        {
            K_Core core = new K_Core(false, new Test_Boot_State());
            Assert.Null(core.Observation.Registry);
            core.Dispose();
        }
    }
}
