using System;
using System.IO;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 实体数据集写回冒烟——往返一致、校验先行零写盘、原文件不动、包名保留、临时件清理。
    /// 走真实 `KRT_File_IO` 与真实 `KRT_Entity_Set.Load`，不替身。
    /// </summary>
    public sealed class ED_Set_Writer_Tests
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
        /// 一份合法实体数据集——含包名，三类型（一 breakable 两 deco）、一资产。
        /// </summary>
        /// <returns>文本。</returns>
        private static string Legal_Entity_Set()
        {
            return Head()
                + "Kind:Entity_Set\n"
                + "#EntitySet\nName:test\nNext_Type_Id:4\n"
                + "#Assets\n1:tree_mesh|res://a.tscn\n"
                + "#Types\n1:tree|breakable|1\n2:rock|deco|0\n3:bush|deco|0\n"
                + "#Params\n"
                + "1:1|radius|l|150000\n1:2|height|l|600000\n1:3|hp_max|l|100000\n1:4|block|b|true\n"
                + "1:5|pick_shape|b|true\n1:6|pick_radius|i|150000\n1:7|pick_height|i|600000\n1:8|pass_level|s|walk\n"
                + "2:1|radius|l|100000\n2:2|height|l|120000\n"
                + "2:3|pick_shape|b|true\n2:4|pick_radius|i|100000\n2:5|pick_height|i|120000\n2:6|pass_level|s|walk\n"
                + "3:1|radius|l|80000\n3:2|height|l|90000\n"
                + "3:3|pick_shape|b|true\n3:4|pick_radius|i|80000\n3:5|pick_height|i|90000\n3:6|pass_level|s|walk\n";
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
        /// 一份合法装饰物文件——两条实例，类型号指向 deco 类型（2 / 3）。
        /// </summary>
        /// <returns>文件字节。</returns>
        private static byte[] Legal_Deco_Bytes()
        {
            string head = Head() + "Kind:Deco_Set\n#Deco\nName:test\n#Binary\n";
            byte[] head_bytes = Encoding.UTF8.GetBytes(head);
            byte[] body = new byte[36];
            Write_U16(body, 0, 2);
            Write_I32(body, 2, 1000);
            Write_I32(body, 6, 2000);
            Write_I32(body, 10, 3000);
            Write_U16(body, 18, 3);
            Write_I32(body, 20, 4000);
            Write_I32(body, 24, 5000);
            Write_I32(body, 28, 6000);
            Write_U16(body, 34, 1200);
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
        /// 建一个临时数据目录——测试基础设施，结束后由用例删除。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private static string New_Dir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_writer_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>
        /// 往返一致——写回后可被真实解析器读回，类型 / 水位 / 参数与模型一致，无临时件残留。
        /// </summary>
        [Fact]
        public void Write_Should_Roundtrip_Through_Real_Parser()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = Load_Model();
                int type_id;
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Type("grass", Entity_Category.Deco, 1, out type_id));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(type_id, "radius", 50000));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(type_id, "height", 60000));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Bool(type_id, "pick_shape", true));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Int(type_id, "pick_radius", 50000));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Int(type_id, "pick_height", 60000));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Str(type_id, "pass_level", "walk"));

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.True(result == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Entity_Set? parsed = KRT_Entity_Set.Load(io.Read_Bytes(path), path, null, out load_error);
                Assert.True(parsed != null, load_error);
                Assert.Equal(model.Type_Count, parsed!.Type_Count);
                Assert.Equal(model.Next_Type_Id, parsed.Next_Type_Id);
                Assert.Equal(model.Asset_Count, parsed.Asset_Count);
                Assert.Equal("grass", parsed.Get_Type_Key(type_id));
                Assert.Equal(50000, parsed.Get_Long(type_id, "radius"));
                Assert.Equal(60000, parsed.Get_Long(type_id, "height"));
                Assert.True(parsed.Get_Bool(type_id, "pick_shape"));
                Assert.Equal(50000, parsed.Get_Int(type_id, "pick_radius"));
                Assert.Equal(60000, parsed.Get_Int(type_id, "pick_height"));
                Assert.Equal(6, parsed.Get_Param_Count(type_id));

                string[] leftovers = Directory.GetFiles(dir, "*.tmp");
                Assert.Empty(leftovers);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 校验先行——模型不合法时拒绝且零写盘（目标文件不产生）。
        /// </summary>
        [Fact]
        public void Write_Should_Reject_Invalid_Model_Without_Touching_Disk()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = Load_Model();
                int type_id;
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Type("grass", Entity_Category.Deco, 0, out type_id));

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.Equal(ED_Edit_Result.Save_Validate_Failed, result);
                Assert.True(error.Length > 0);
                Assert.False(io.Exists(path));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 已有文件 + 校验失败——原文件字节不变（保存是原子的，失败不留半成品）。
        /// </summary>
        [Fact]
        public void Write_Failure_Should_Keep_Existing_File_Intact()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                io.Write_Text(path, Legal_Entity_Set());
                byte[] before = io.Read_Bytes(path);

                ED_Edit_Model model = Load_Model();
                int type_id;
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Type("grass", Entity_Category.Deco, 0, out type_id));

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.Equal(ED_Edit_Result.Save_Validate_Failed, result);

                byte[] after = io.Read_Bytes(path);
                Assert.Equal(before.Length, after.Length);
                for (int i = 0; i < before.Length; i = i + 1)
                {
                    if (before[i] != after[i])
                    {
                        Assert.Fail("第 " + i + " 字节发生变化——失败保存污染了原文件");
                    }
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 包名保留——原文件的 `Name` 行不属编辑面，写回时原样带出。
        /// </summary>
        [Fact]
        public void Write_Should_Preserve_Set_Name()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                io.Write_Text(path, Legal_Entity_Set());

                ED_Edit_Model model = Load_Model();
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Place_Instance(2, 10, 20, 30));

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.True(result == ED_Edit_Result.Save_OK, error);
                string text = io.Read_Text(path);
                Assert.True(text.Contains("Name:test", StringComparison.Ordinal));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 删除后的跳号——写回不补空洞，水位不回退（类型号不复用）。
        /// </summary>
        [Fact]
        public void Write_Should_Keep_Holes_And_Watermark()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "entity_base.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = Load_Model();
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Type(1));
                Assert.Equal(4, model.Next_Type_Id);

                string error;
                ED_Edit_Result result = ED_Set_Writer.Write(model, path, io, out error);
                Assert.True(result == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Entity_Set? parsed = KRT_Entity_Set.Load(io.Read_Bytes(path), path, null, out load_error);
                Assert.True(parsed != null, load_error);
                Assert.Equal(0, parsed!.Get_Type_Key(1).Length);
                Assert.Equal(4, parsed.Next_Type_Id);
                Assert.Equal(2, parsed.Type_Count);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
