using System;
using System.IO;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 参数值校验冒烟（K94）——值按类型字符可解析 · 保留字符拒绝 · 受影响面最小校验（引用型参数）· 写回往返。
    /// 数据面用真实 `KRT_Entity_Set` / `KRT_Deco_Set` 解析器构造，不手搓查询面替身。
    /// </summary>
    public sealed class ED_Param_Validation_Tests
    {
        /// <summary>
        /// 版本头。
        /// </summary>
        /// <returns>头文本。</returns>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\n";
        }

        /// <summary>
        /// 一份合法实体数据集——四类型（buff / skill / item / deco），item 带引用型参数。
        /// </summary>
        /// <returns>文本。</returns>
        private static string Legal_Entity_Set()
        {
            return Head()
                + "Kind:Entity_Set\n"
                + "#EntitySet\nName:test\nNext_Type_Id:5\n"
                + "#Assets\n1:test_mesh|res://a.tscn\n"
                + "#Types\n"
                + "1:test_buff|buff|0\n"
                + "2:test_skill|skill|0\n"
                + "3:test_item|item|0\n"
                + "4:test_deco|deco|0\n"
                + "#Params\n"
                + "1:1|mod_target|s|hp_max\n"
                + "1:2|mod_op|s|add\n"
                + "1:3|default_value|l|1000\n"
                + "1:4|duration_ms|i|0\n"
                + "1:5|stack_max|i|1\n"
                + "1:6|dispellable|b|false\n"
                + "2:1|cd_ms|i|1000\n"
                + "2:2|cast_ms|i|100\n"
                + "2:3|range|l|5000\n"
                + "3:1|radius|l|1000\n"
                + "3:2|height|l|2000\n"
                + "3:3|grant_buff|i|1\n"
                + "3:4|grant_skill|i|2\n"
                + "3:5|pick_shape|b|true\n"
                + "3:6|pick_radius|i|1000\n"
                + "3:7|pick_height|i|2000\n"
                + "3:8|pass_level|s|walk\n"
                + "4:1|radius|l|1000\n"
                + "4:2|height|l|2000\n"
                + "4:3|pick_shape|b|true\n"
                + "4:4|pick_radius|i|1000\n"
                + "4:5|pick_height|i|2000\n"
                + "4:6|pass_level|s|walk\n";
        }

        /// <summary>
        /// 写 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_U16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>
        /// 写 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_I32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// 一份合法装饰物文件——一条实例，类型号指向 deco 类型 4。
        /// </summary>
        /// <returns>文件字节。</returns>
        private static byte[] Legal_Deco_Bytes()
        {
            string head = Head() + "Kind:Deco_Set\n#Deco\nName:test\n#Binary\n";
            byte[] head_bytes = Encoding.UTF8.GetBytes(head);
            byte[] body = new byte[18];
            Write_U16(body, 0, 4);
            Write_I32(body, 2, 1000);
            Write_I32(body, 6, 2000);
            Write_I32(body, 10, 3000);
            Write_U16(body, 14, 0);
            Write_U16(body, 16, 1000);
            byte[] data = new byte[head_bytes.Length + body.Length];
            Array.Copy(head_bytes, 0, data, 0, head_bytes.Length);
            Array.Copy(body, 0, data, head_bytes.Length, body.Length);
            return data;
        }

        /// <summary>
        /// 解析一份合法实体数据集。
        /// </summary>
        /// <returns>数据集查询面。</returns>
        private static I_Entity_Set Load_Set()
        {
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Encoding.UTF8.GetBytes(Legal_Entity_Set()), "entity.txt", null, out error);
            Assert.True(set != null, error);
            return set!;
        }

        /// <summary>
        /// 解析一份合法装饰物文件。
        /// </summary>
        /// <returns>装饰物查询面。</returns>
        private static I_Deco_Set Load_Deco()
        {
            string error;
            KRT_Deco_Set? deco = KRT_Deco_Set.Load(Legal_Deco_Bytes(), "deco.bin", null, out error);
            Assert.True(deco != null, error);
            return deco!;
        }

        /// <summary>
        /// 从两份真实数据面拷入模型。
        /// </summary>
        /// <returns>编辑模型。</returns>
        private static ED_Edit_Model Load_Model()
        {
            return ED_Edit_Model.From(Load_Set(), Load_Deco());
        }

        /// <summary>
        /// 值合法性——四类型字符各按自身口径判，未知类型字符一律拒。
        /// </summary>
        [Fact]
        public void Is_Valid_Param_Value_Should_Check_Each_Kind()
        {
            Assert.True(ED_Edit_Model.Is_Valid_Param_Value("l", "150000"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("l", "abc"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("l", "1.5"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("l", ""));

            Assert.True(ED_Edit_Model.Is_Valid_Param_Value("i", "150000"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("i", "2147483648"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("i", "12x"));

            Assert.True(ED_Edit_Model.Is_Valid_Param_Value("b", "true"));
            Assert.True(ED_Edit_Model.Is_Valid_Param_Value("b", "false"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("b", "True"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("b", "1"));

            Assert.True(ED_Edit_Model.Is_Valid_Param_Value("s", "hp_max"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a:b"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a|b"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a#b"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a<b"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a>b"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a\nb"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("s", "a\rb"));

            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("x", "1"));
            Assert.False(ED_Edit_Model.Is_Valid_Param_Value("l", null!));
        }

        /// <summary>
        /// 设参数——非法值被拒且模型值不变；合法值照常写入。
        /// </summary>
        [Fact]
        public void Set_Param_Text_Should_Reject_Invalid_Value()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Set_Param_Text(1, "default_value", "l", "abc"));
            Assert.True(model.Last_Error.Length > 0);
            ED_Edit_Model.Type_Row? row = model.Get_Type(1);
            Assert.True(row != null);
            Assert.Equal("1000", row!.Params[2].Value_Text);

            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Set_Param_Text(1, "mod_target", "s", "a:b"));
            Assert.Equal("hp_max", row.Params[0].Value_Text);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(1, "default_value", 2000));
            Assert.Equal("2000", row.Params[2].Value_Text);
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Str(1, "mod_target", "move_speed"));
            Assert.Equal("move_speed", row.Params[0].Value_Text);
        }

        /// <summary>
        /// 最小校验——合法模型通过；引用型参数指错类别 / 不存在类型号即拒；未知类型号拒。
        /// </summary>
        [Fact]
        public void Validate_Type_Params_Should_Catch_Bad_References()
        {
            ED_Edit_Model model = Load_Model();
            string error;
            Assert.True(model.Validate_Type_Params(1, out error));
            Assert.True(model.Validate_Type_Params(3, out error));
            Assert.Equal(string.Empty, error);
            Assert.False(model.Validate_Type_Params(99, out error));
            Assert.True(error.Length > 0);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Int(3, "grant_buff", 2));
            Assert.False(model.Validate_Type_Params(3, out error));
            Assert.True(error.Contains("引用类别不符", StringComparison.Ordinal));

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Int(3, "grant_buff", 99));
            Assert.False(model.Validate_Type_Params(3, out error));
            Assert.True(error.Contains("引用类型不存在", StringComparison.Ordinal));

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Int(3, "grant_buff", 1));
            Assert.True(model.Validate_Type_Params(3, out error));
        }

        /// <summary>
        /// 改值写回——真实写回链落盘后重装，改后的值读回一致（应用往返的核心链）。
        /// </summary>
        [Fact]
        public void Param_Change_Should_Roundtrip_Through_Writer()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_param_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = Load_Model();
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(1, "default_value", 2000));

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.True(result == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Entity_Set? parsed = KRT_Entity_Set.Load(io.Read_Bytes(path), path, null, out load_error);
                Assert.True(parsed != null, load_error);
                Assert.Equal(2000, parsed!.Get_Long(1, "default_value"));
                Assert.Equal("hp_max", parsed.Get_Str(1, "mod_target"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
