using System;
using System.IO;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 地图写回编码冒烟——三段编码 + 长度自校验：实图字节 == 原文件，小图编码经 `KRT_Runtime.Load_Map` 回读一致。
    /// </summary>
    public sealed class ED_Map_Writer_Tests
    {
        /// <summary>
        /// 实图编码——仓库 `Data/map_base.bin` 装载 → `From` → `Encode`，字节数 == 原长且逐字节相同。
        /// </summary>
        [Fact]
        public void Encode_Real_Map_Should_Match_Original_File()
        {
            ED_Workspace workspace = ED_Workspace.Load_Default();
            Assert.True(workspace.Loaded, workspace.Last_Error);
            I_File_IO io = workspace.Runtime.File_IO;
            string path = Path.Combine(workspace.Data_Dir, ED_Data_Locator.Map_File_Name);
            byte[] original = io.Read_Bytes(path);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(workspace.Runtime.Map);

            string error;
            byte[] bytes = ED_Map_Writer.Encode(model, out error);
            Assert.Equal(string.Empty, error);
            Assert.Equal(original.Length, bytes.Length);

            int diff_index = -1;
            for (int i = 0; i < original.Length; i = i + 1)
            {
                if (original[i] != bytes[i])
                {
                    diff_index = i;
                    break;
                }
            }
            Assert.True(diff_index < 0, "编码字节与原文件不等 ｜ 首个差异 @" + diff_index);
        }

        /// <summary>
        /// 小图编码回读——编码 → 写临时文件 → `KRT_Runtime.Load_Map` 重新装载，三层与地形表逐项一致。
        /// </summary>
        [Fact]
        public void Encode_Small_Map_Should_Reload_With_Same_Layers()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Set_Name("small_map");
            map.Add_Terrain("grass", 0, 1000, true);
            map.Add_Terrain("rock", 1, 0, false);
            map.Set_Pass_Level(0, 0, Pass_Level.Block_Walk);
            map.Set_Pass_Level(5, 3, Pass_Level.Block_Fly);
            map.Set_Pass_Level(11, 7, Pass_Level.Block_Exist);
            map.Set_Terrain(0, 0, 2);
            map.Set_Terrain(1, 0, 1);
            map.Set_Terrain(2, 1, 2);
            map.Set_Vertex_Height(0, 0, 750);
            map.Set_Vertex_Height(1, 1, 1250);
            map.Set_Vertex_Height(3, 2, -500);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            string error;
            byte[] bytes = ED_Map_Writer.Encode(model, out error);
            Assert.Equal(string.Empty, error);
            Assert.True(bytes.Length > 0);

            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_map_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "map_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                io.Write_Durable(path, bytes);
                KRT_Runtime runtime = new KRT_Runtime(false);
                Assert.True(runtime.Load_Map(path), runtime.Map_Last_Error);
                I_Map parsed = runtime.Map;

                Assert.Equal("small_map", parsed.Name);
                Assert.Equal(3, parsed.Size_X);
                Assert.Equal(2, parsed.Size_Y);
                Assert.Equal(100000, parsed.Cell_Size);
                Assert.Equal(2, parsed.Terrain_Count);
                Assert.Equal("grass", parsed.Get_Terrain_Key(1));
                Assert.Equal("rock", parsed.Get_Terrain_Key(2));
                Assert.Equal(0, parsed.Get_Terrain_Atlas(1));
                Assert.Equal(1000, parsed.Get_Terrain_Cost(1));
                Assert.True(parsed.Get_Terrain_Buildable(1));
                Assert.False(parsed.Get_Terrain_Buildable(2));

                for (int sy = 0; sy < map.Size_Y * I_Map.Sub_Per_Cell; sy = sy + 1)
                {
                    for (int sx = 0; sx < map.Size_X * I_Map.Sub_Per_Cell; sx = sx + 1)
                    {
                        Assert.Equal(model.Get_Pass_Level(sx, sy), parsed.Get_Pass_Level(sx, sy));
                    }
                }
                for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
                {
                    for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                    {
                        Assert.Equal(model.Get_Terrain(gx, gy), parsed.Get_Terrain(gx, gy));
                    }
                }
                for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
                {
                    for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                    {
                        Assert.Equal(model.Get_Vertex_Height(vx, vy), parsed.Get_Vertex_Height(vx, vy));
                    }
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 空模型——返回空数组并写 error（不抛异常、不静默返回空）。
        /// </summary>
        [Fact]
        public void Encode_Null_Model_Should_Fail_With_Error()
        {
            string error;
            byte[] bytes = ED_Map_Writer.Encode(null!, out error);
            Assert.Empty(bytes);
            Assert.True(error.Length > 0);
        }

        /// <summary>
        /// 落盘工序——保存成功出摘要、文件字节与编码一致、临时件清理、重装回读逐层一致。
        /// </summary>
        [Fact]
        public void Write_Should_Save_And_Readback_Consistent()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Set_Name("small_map");
            map.Add_Terrain("grass", 0, 1000, true);
            map.Add_Terrain("rock", 1, 0, false);
            map.Set_Pass_Level(5, 3, Pass_Level.Block_Fly);
            map.Set_Terrain(1, 0, 2);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);
            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, 1250));
            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(3, 2, -500));

            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_map_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "map_base.bin");
                KRT_File_IO io = new KRT_File_IO();
                string error;
                byte[] expected = ED_Map_Writer.Encode(model, out error);
                Assert.Equal(string.Empty, error);

                string summary;
                ED_Map_Edit_Result result = ED_Map_Writer.Write(model, path, io, out summary, out error);
                Assert.True(result == ED_Map_Edit_Result.Save_OK, error);
                Assert.Equal(string.Empty, error);
                Assert.Contains("地图已保存", summary);
                Assert.Contains("3×2", summary);
                Assert.Contains(" B ｜ 指纹 ", summary);

                byte[] on_disk = io.Read_Bytes(path);
                Assert.Equal(expected.Length, on_disk.Length);
                for (int i = 0; i < expected.Length; i = i + 1)
                {
                    Assert.Equal(expected[i], on_disk[i]);
                }
                Assert.Single(Directory.GetFiles(dir));

                KRT_Runtime runtime = new KRT_Runtime(io, false);
                Assert.True(runtime.Load_Map(path), runtime.Map_Last_Error);
                I_Map parsed = runtime.Map;
                Assert.Equal("small_map", parsed.Name);
                Assert.Equal(model.Get_Vertex_Height(1, 1), parsed.Get_Vertex_Height(1, 1));
                Assert.Equal(model.Get_Vertex_Height(3, 2), parsed.Get_Vertex_Height(3, 2));
                Assert.Equal(model.Get_Pass_Level(5, 3), parsed.Get_Pass_Level(5, 3));
                Assert.Equal(model.Get_Terrain(1, 0), parsed.Get_Terrain(1, 0));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 保存前失败——空模型 / 空路径返回 `Save_Validate_Failed` 且零写盘。
        /// </summary>
        [Fact]
        public void Write_Invalid_Args_Should_Return_Validate_Failed()
        {
            KRT_File_IO io = new KRT_File_IO();
            string summary;
            string error;
            ED_Map_Edit_Result result = ED_Map_Writer.Write(null!, "x", io, out summary, out error);
            Assert.Equal(ED_Map_Edit_Result.Save_Validate_Failed, result);
            Assert.True(error.Length > 0);
            Assert.Equal(string.Empty, summary);

            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);
            result = ED_Map_Writer.Write(model, string.Empty, io, out summary, out error);
            Assert.Equal(ED_Map_Edit_Result.Save_Validate_Failed, result);
            Assert.True(error.Length > 0);
        }
    }
}
