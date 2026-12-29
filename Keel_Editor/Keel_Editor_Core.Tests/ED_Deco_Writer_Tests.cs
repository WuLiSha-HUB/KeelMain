using System;
using System.IO;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 装饰物写回冒烟——往返逐字节一致、实例体长度整除、范围越界拒绝、包名保留、类型引用核对。
    /// 走真实 `KRT_File_IO` 与真实 `KRT_Deco_Set.Load`，不替身。
    /// </summary>
    public sealed class ED_Deco_Writer_Tests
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
        /// 一份合法实体数据集——类型 1 breakable、类型 2 / 3 deco。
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
        /// 构造一份装饰物文件字节——按给定类型号与坐标逐条写入。
        /// </summary>
        /// <param name="type_ids">各实例的类型号。</param>
        /// <returns>文件字节。</returns>
        private static byte[] Deco_Bytes(int[] type_ids)
        {
            string head = Head() + "Kind:Deco_Set\n#Deco\nName:test\n#Binary\n";
            byte[] head_bytes = Encoding.UTF8.GetBytes(head);
            byte[] body = new byte[type_ids.Length * 18];
            for (int i = 0; i < type_ids.Length; i = i + 1)
            {
                int at = i * 18;
                Write_U16(body, at, type_ids[i]);
                Write_I32(body, at + 2, 1000 + i);
                Write_I32(body, at + 6, 2000 + i);
                Write_I32(body, at + 10, 3000 + i);
                Write_U16(body, at + 14, i);
                Write_U16(body, at + 16, 1000);
            }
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
        /// 解析一份装饰物文件。
        /// </summary>
        /// <param name="type_ids">实例类型号序列。</param>
        /// <returns>装饰物查询面。</returns>
        private static I_Deco_Set Load_Deco(int[] type_ids)
        {
            string error;
            KRT_Deco_Set? deco = KRT_Deco_Set.Load(Deco_Bytes(type_ids), "deco.bin", null, out error);
            Assert.True(deco != null, error);
            return deco!;
        }

        /// <summary>
        /// 建一个临时数据目录——测试基础设施，结束后由用例删除。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private static string New_Dir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_deco_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>
        /// 往返一致——写回后实例数、坐标、朝向、缩放与模型一致。
        /// </summary>
        [Fact]
        public void Write_Should_Roundtrip_Instances()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 2, 3 }));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Place_Instance(2, -500, 600, 700));

                string error;
                ED_Edit_Result result = ED_Deco_Writer.Write(model, path, io, out error);
                Assert.True(result == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Deco_Set? parsed = KRT_Deco_Set.Load(io.Read_Bytes(path), path, null, out load_error);
                Assert.True(parsed != null, load_error);
                Assert.Equal(3, parsed!.Count);
                Deco_Instance? third = parsed.Get_Instance(2);
                Assert.True(third.HasValue);
                Assert.Equal(2, third!.Value.Type_Id);
                Assert.Equal(-500, third.Value.X);
                Assert.Equal(600, third.Value.Y);
                Assert.Equal(700, third.Value.Z);
                Assert.Equal(0, third.Value.Yaw);
                Assert.Equal(1000, third.Value.Scale);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 字节形态——实例体长度是 18 的整数倍，且条数与模型一致。
        /// </summary>
        [Fact]
        public void Write_Should_Emit_18_Byte_Bodies()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 2, 2, 3, 3, 3 }));

                string error;
                Assert.True(ED_Deco_Writer.Write(model, path, io, out error) == ED_Edit_Result.Save_OK, error);

                byte[] data = io.Read_Bytes(path);
                int tag_start = Find_Tag(data);
                Assert.True(tag_start > 0);
                int body_length = data.Length - tag_start - 8;
                Assert.Equal(0, body_length % ED_Deco_Writer.Instance_Bytes);
                Assert.Equal(model.Instance_Count, body_length / ED_Deco_Writer.Instance_Bytes);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 范围越界——`u16` 字段（朝向 / 缩放）超出范围即拒，零写盘。
        /// </summary>
        [Fact]
        public void Write_Should_Reject_Out_Of_Range()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 2 }));
                ED_Edit_Model.Instance_Row? row = model.Get_Instance(0);
                Assert.True(row != null);
                row!.Yaw = 70000;

                string error;
                ED_Edit_Result result = ED_Deco_Writer.Write(model, path, io, out error);
                Assert.Equal(ED_Edit_Result.Save_Validate_Failed, result);
                Assert.True(error.Contains("朝向", StringComparison.Ordinal));
                Assert.False(io.Exists(path));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 类型引用核对——实例指向非 deco 类型时拒绝（解析器不查类别，此判定由写回件承担）。
        /// </summary>
        [Fact]
        public void Write_Should_Reject_Non_Deco_Type()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 1, 2 }));

                string error;
                ED_Edit_Result result = ED_Deco_Writer.Write(model, path, io, out error);
                Assert.Equal(ED_Edit_Result.Save_Validate_Failed, result);
                Assert.True(error.Contains("不是 deco", StringComparison.Ordinal));
                Assert.False(io.Exists(path));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 包名保留——原文件的 `Name` 行写回时原样带出。
        /// </summary>
        [Fact]
        public void Write_Should_Preserve_Set_Name()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                io.Write_Durable(path, Deco_Bytes(new int[] { 2 }));
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 2 }));

                string error;
                Assert.True(ED_Deco_Writer.Write(model, path, io, out error) == ED_Edit_Result.Save_OK, error);

                byte[] data = io.Read_Bytes(path);
                int tag_start = Find_Tag(data);
                string header = Encoding.UTF8.GetString(data, 0, tag_start);
                Assert.True(header.Contains("Name:test", StringComparison.Ordinal));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 空实例表——写出合法文件（0 条），回读成功且 Count 为 0。
        /// </summary>
        [Fact]
        public void Write_Should_Support_Empty_Instance_List()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "deco_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                ED_Edit_Model model = ED_Edit_Model.From(Load_Set(), Load_Deco(new int[] { 2, 3 }));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Instance(1));
                Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Instance(0));

                string error;
                Assert.True(ED_Deco_Writer.Write(model, path, io, out error) == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Deco_Set? parsed = KRT_Deco_Set.Load(io.Read_Bytes(path), path, null, out load_error);
                Assert.True(parsed != null, load_error);
                Assert.Equal(0, parsed!.Count);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 定位二进制段标记起点——未找到返回 -1。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点偏移。</returns>
        private static int Find_Tag(byte[] data)
        {
            byte[] tag = Encoding.UTF8.GetBytes("#Binary\n");
            int limit = data.Length - tag.Length;
            for (int i = 0; i <= limit; i = i + 1)
            {
                bool hit = true;
                for (int k = 0; k < tag.Length; k = k + 1)
                {
                    if (data[i + k] != tag[k])
                    {
                        hit = false;
                        break;
                    }
                }
                if (hit == true)
                {
                    return i;
                }
            }
            return -1;
        }
        /// <summary>
        /// 真实数据往返——装载仓库 `Data/` 三包，两份写回到临时目录后重新解析，
        /// 类型数 / 水位 / 实例数一致，且「写→读→再写」两次字节相同（写回幂等）。
        /// </summary>
        [Fact]
        public void Write_Real_Data_Should_Roundtrip_And_Be_Idempotent()
        {
            ED_Workspace workspace = ED_Workspace.Load_Default();
            Assert.True(workspace.Loaded, workspace.Last_Error);
            ED_Edit_Model model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            Assert.True(model.Type_Count > 0);
            Assert.Equal(workspace.Runtime.Deco_Set.Count, model.Instance_Count);

            string dir = New_Dir();
            try
            {
                I_File_IO io = workspace.Runtime.File_IO;
                string entity_path = Path.Combine(dir, "entity_base.txt");
                string deco_path = Path.Combine(dir, "deco_base.bin");
                string error;
                Assert.True(ED_Set_Writer.Write(model, entity_path, io, out error) == ED_Edit_Result.Save_OK, error);
                Assert.True(ED_Deco_Writer.Write(model, deco_path, io, out error) == ED_Edit_Result.Save_OK, error);

                string load_error;
                KRT_Entity_Set? entity = KRT_Entity_Set.Load(io.Read_Bytes(entity_path), entity_path, null, out load_error);
                Assert.True(entity != null, load_error);
                KRT_Deco_Set? deco = KRT_Deco_Set.Load(io.Read_Bytes(deco_path), deco_path, null, out load_error);
                Assert.True(deco != null, load_error);
                Assert.Equal(model.Type_Count, entity!.Type_Count);
                Assert.Equal(model.Next_Type_Id, entity.Next_Type_Id);
                Assert.Equal(model.Asset_Count, entity.Asset_Count);
                Assert.Equal(model.Instance_Count, deco!.Count);

                byte[] first_deco = io.Read_Bytes(deco_path);
                byte[] first_entity = io.Read_Bytes(entity_path);
                ED_Edit_Model again = ED_Edit_Model.From(entity, deco);
                Assert.True(ED_Set_Writer.Write(again, entity_path, io, out error) == ED_Edit_Result.Save_OK, error);
                Assert.True(ED_Deco_Writer.Write(again, deco_path, io, out error) == ED_Edit_Result.Save_OK, error);
                Assert.Equal(first_deco.Length, io.Read_Bytes(deco_path).Length);
                Assert.Equal(first_entity.Length, io.Read_Bytes(entity_path).Length);
                byte[] second_deco = io.Read_Bytes(deco_path);
                for (int i = 0; i < first_deco.Length; i = i + 1)
                {
                    if (first_deco[i] != second_deco[i])
                    {
                        Assert.Fail("装饰物写回非幂等：第 " + i + " 字节不同");
                    }
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
