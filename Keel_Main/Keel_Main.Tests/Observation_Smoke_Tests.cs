using System;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 观测面冒烟——观测模块:接入开关、静默 10 帧采集、debug 每帧采集、耗时独立。
    /// 全程零墙钟:推完帧池直接 Dispose 排空，不 sleep 不轮询。
    /// </summary>
    public class Observation_Smoke_Tests
    {
        /// <summary>
        /// 接入关——不采集，最近输出为空。
        /// </summary>
        [Fact]
        public void Observation_Disabled_Should_Not_Collect()
        {
            K_Core core = new K_Core(false, new Test_Boot_State(), Core_Start.New_Game("test_seed"));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(Build_Rows(20));
            core.Dispose();

            Assert.False(core.Observation.Enabled);
            Assert.Equal(string.Empty, core.Observation.Get_Latest());
        }

        /// <summary>
        /// 接入开·静默——满 10 帧采集一次最简报（Core Info）。
        /// </summary>
        [Fact]
        public void Observation_Idle_Should_Collect_Every_10_Frames()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(Build_Rows(10));
            core.Dispose();

            Assert.True(core.Observation.Enabled);
            Assert.Contains("#Core", core.Observation.Get_Latest());
        }

        /// <summary>
        /// 静默态不足 10 帧——尚未采集。
        /// </summary>
        [Fact]
        public void Observation_Idle_Before_10_Frames_Should_Be_Empty()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(Build_Rows(9));
            core.Dispose();

            Assert.Equal(string.Empty, core.Observation.Get_Latest());
        }

        /// <summary>
        /// debug 开——每帧采集（含画面帧段）。
        /// </summary>
        [Fact]
        public void Observation_Debug_Should_Collect_All_Sources()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            core.Observation.Debug_Mode = true;
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(Build_Rows(1));
            core.Dispose();

            string latest = core.Observation.Get_Latest();
            Assert.Contains("#Core", latest);
            Assert.Contains("#Int", latest);
        }

        /// <summary>
        /// 观测耗时非负——与内核帧耗时分开计。
        /// </summary>
        [Fact]
        public void Observation_Cost_Should_Be_Non_Negative()
        {
            K_Core core = new K_Core(true, new Test_Boot_State(), Core_Start.New_Game("test_seed"), new File_IO_Fake());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(Build_Rows(10));
            core.Dispose();

            Assert.True(core.Observation.Observation_Cost_Ms >= 0);
        }

        /// <summary>
        /// 造 N 个空帧。
        /// </summary>
        /// <param name="count">帧数。</param>
        /// <returns>空帧数组。</returns>
        private static Frame_Row[] Build_Rows(int count)
        {
            Frame_Row[] rows = new Frame_Row[count];
            for (int i = 0; i < count; i = i + 1)
            {
                rows[i] = default(Frame_Row);
            }
            return rows;
        }
    }
}
