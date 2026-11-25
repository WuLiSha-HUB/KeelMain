using System;
using System.IO;
using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 配置读写——往返落盘、缺文件播种。
    /// 用例一律走临时文件，不触碰 console 真实配置。
    /// </summary>
    public class KC_Config_Tests
    {
        /// <summary>
        /// 写后读回——三项值原样还原。
        /// </summary>
        [Fact]
        public void Save_Then_Load_Should_Round_Trip()
        {
            string path = Path.Combine(Path.GetTempPath(), "keel_console_cfg_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                KC_Config written = new KC_Config();
                written.Auto_Debug = false;
                written.Poll_Ms = 2500;
                written.Log_Limit = 1234;
                written.Save(path);

                KC_Config loaded = new KC_Config();
                loaded.Load(path);

                Assert.False(loaded.Auto_Debug);
                Assert.Equal(2500, loaded.Poll_Ms);
                Assert.Equal(1234, loaded.Log_Limit);
            }
            finally
            {
                if (File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
        }

        /// <summary>
        /// 缺文件时读取——按默认值播种一份配置文件。
        /// </summary>
        [Fact]
        public void Load_Missing_File_Should_Seed_Default()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keel_console_cfg_dir_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "config.txt");
            try
            {
                KC_Config config = new KC_Config();
                config.Load(path);

                Assert.True(File.Exists(path));
                Assert.True(config.Auto_Debug);
                Assert.Equal(1000, config.Poll_Ms);
                Assert.Equal(5000, config.Log_Limit);
            }
            finally
            {
                if (Directory.Exists(dir) == true)
                {
                    Directory.Delete(dir, true);
                }
            }
        }
    }
}
