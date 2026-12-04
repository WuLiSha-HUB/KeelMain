using System;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 数据集冒烟——多包加载、下标索引、覆盖语义、校验拒绝与越界出声。
    /// </summary>
    public sealed class Data_Set_Tests
    {
        /// <summary>
        /// 版本头——协议取当前程序集主次两段。
        /// </summary>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:DataSet\n";
        }

        /// <summary>
        /// 加载一个合法包——类型下标与参数下标可查，值按类型字符取回。
        /// </summary>
        [Fact]
        public void Load_Should_Index_Types_And_Params()
        {
            string pack = Head()
                + "#Types\n"
                + "1:unit_soldier|tg_dogs_entity|Dogs\n"
                + "2:skill_fireball|tg_dogs_skill|Dogs\n"
                + "#Params\n"
                + "1:1|radius|l|16000\n"
                + "1:2|hp_max|l|100000\n"
                + "2:1|dmg|l|5000\n"
                + "2:2|cooldown_ms|i|3000\n"
                + "2:3|name|s|火球\n"
                + "2:4|pierce|b|true\n";
            File_IO_Fake io = new File_IO_Fake();
            io.Write_Text("data/base.txt", pack);
            KRT_Data_Set set = new KRT_Data_Set(io, new Log_Fake());
            Assert.True(set.Load("data/base.txt"));
            Assert.Equal(2, set.Type_Count);
            Assert.Equal(1, set.Find_Type("unit_soldier"));
            int skill = set.Find_Type("skill_fireball");
            Assert.Equal(2, skill);
            Assert.Equal("tg_dogs_skill", set.Get_Unit_Key(skill));
            Assert.Equal("Dogs", set.Get_Category(skill));
            Assert.Equal(4, set.Get_Param_Count(skill));
            Assert.Equal(5000L, set.Get_Long_At(skill, 1));
            Assert.Equal(3000L, set.Get_Long_At(skill, 2));
            Assert.Equal("火球", set.Get_Str_At(skill, 3));
            Assert.True(set.Get_Bool_At(skill, 4));
            Assert.Equal(1, set.Find_Param(skill, "dmg"));
            Assert.Equal(0, set.Find_Param(skill, "nope"));
        }

        /// <summary>
        /// 多包叠加——后包覆盖同类型同参数，类型下标与参数下标保持不变。
        /// </summary>
        [Fact]
        public void Multi_Pack_Should_Override_In_Place()
        {
            File_IO_Fake io = new File_IO_Fake();
            io.Write_Text("data/base.txt", Head()
                + "#Types\n1:unit_soldier|tg_dogs_entity|Dogs\n"
                + "#Params\n1:1|radius|l|16000\n");
            io.Write_Text("data/ext.txt", Head()
                + "#Types\n1:unit_soldier|tg_dogs_entity|Dogs\n"
                + "#Params\n1:1|radius|l|20000\n");
            KRT_Data_Set set = new KRT_Data_Set(io, new Log_Fake());
            Assert.True(set.Load("data/base.txt"));
            string first_hash = set.Hash;
            Assert.True(set.Load("data/ext.txt"));
            Assert.Equal(1, set.Type_Count);
            Assert.Equal(1, set.Find_Type("unit_soldier"));
            Assert.Equal(20000L, set.Get_Long_At(1, 1));
            Assert.NotEqual(first_hash, set.Hash);
        }

        /// <summary>
        /// 非法参数类型字符——整包不加载，失败原因可见。
        /// </summary>
        [Fact]
        public void Invalid_Kind_Should_Reject_Pack()
        {
            File_IO_Fake io = new File_IO_Fake();
            io.Write_Text("data/bad.txt", Head()
                + "#Types\n1:unit_soldier|tg_dogs_entity|Dogs\n"
                + "#Params\n1:1|radius|x|16000\n");
            KRT_Data_Set set = new KRT_Data_Set(io, new Log_Fake());
            Assert.False(set.Load("data/bad.txt"));
            Assert.Equal(0, set.Type_Count);
            Assert.Contains("参数值非法", set.Last_Error);
        }

        /// <summary>
        /// 越界取值——返回 0 且失败原因可见（不静默回落）。
        /// </summary>
        [Fact]
        public void Out_Of_Range_Should_Report_And_Return_Zero()
        {
            File_IO_Fake io = new File_IO_Fake();
            io.Write_Text("data/base.txt", Head()
                + "#Types\n1:unit_soldier|tg_dogs_entity|Dogs\n"
                + "#Params\n1:1|radius|l|16000\n");
            KRT_Data_Set set = new KRT_Data_Set(io, new Log_Fake());
            Assert.True(set.Load("data/base.txt"));
            Assert.Equal(0L, set.Get_Long_At(99, 1));
            Assert.Contains("类型下标越界", set.Last_Error);
            Assert.Equal(0L, set.Get_Long_At(1, 99));
            Assert.Contains("参数下标越界", set.Last_Error);
            Assert.Equal(16000L, set.Get_Long_At(1, 1));
            Assert.Equal(string.Empty, set.Last_Error);
        }

        /// <summary>
        /// 类型下标必须从 1 连续——跳号即拒。
        /// </summary>
        [Fact]
        public void Non_Contiguous_Type_Slot_Should_Reject_Pack()
        {
            File_IO_Fake io = new File_IO_Fake();
            io.Write_Text("data/bad.txt", Head()
                + "#Types\n1:unit_soldier|tg_dogs_entity|Dogs\n3:unit_archer|tg_dogs_entity|Dogs\n"
                + "#Params\n");
            KRT_Data_Set set = new KRT_Data_Set(io, new Log_Fake());
            Assert.False(set.Load("data/bad.txt"));
            Assert.Contains("类型下标必须从 1 连续", set.Last_Error);
        }
    }
}
