using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 地图编辑模型冒烟——三层可写副本的装载与边界校验：模型读面 == `I_Map` 只读面。
    /// 数据面用真实 `Data/map_base.bin`（满图全量）与 `KSM_Map_Local`（小图边界）两种来源。
    /// </summary>
    public sealed class ED_Map_Edit_Model_Tests
    {
        /// <summary>
        /// 实图满图比对——装载仓库 `Data/map_base.bin`，三层逐点（子格 / 格 / 格点）全量对照，另比地形表四属性。
        /// </summary>
        [Fact]
        public void From_Real_Map_Should_Match_Read_Only_Map_On_All_Layers()
        {
            ED_Workspace workspace = ED_Workspace.Load_Default();
            Assert.True(workspace.Loaded, workspace.Last_Error);
            I_Map map = workspace.Runtime.Map;
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(map.Name, model.Name);
            Assert.Equal(map.Size_X, model.Size_X);
            Assert.Equal(map.Size_Y, model.Size_Y);
            Assert.Equal(map.Cell_Size, model.Cell_Size);
            Assert.Equal(map.Terrain_Count, model.Terrain_Count);

            int sub_nx = map.Size_X * I_Map.Sub_Per_Cell;
            int sub_ny = map.Size_Y * I_Map.Sub_Per_Cell;
            int pass_mismatch = 0;
            for (int sy = 0; sy < sub_ny; sy = sy + 1)
            {
                for (int sx = 0; sx < sub_nx; sx = sx + 1)
                {
                    if (model.Get_Pass_Level(sx, sy) != map.Get_Pass_Level(sx, sy))
                    {
                        pass_mismatch = pass_mismatch + 1;
                    }
                }
            }
            Assert.True(pass_mismatch == 0, "通行层不一致点 " + pass_mismatch);

            int terrain_mismatch = 0;
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (model.Get_Terrain(gx, gy) != map.Get_Terrain(gx, gy))
                    {
                        terrain_mismatch = terrain_mismatch + 1;
                    }
                }
            }
            Assert.True(terrain_mismatch == 0, "地形层不一致点 " + terrain_mismatch);

            int height_mismatch = 0;
            for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
            {
                for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                {
                    if (model.Get_Vertex_Height(vx, vy) != map.Get_Vertex_Height(vx, vy))
                    {
                        height_mismatch = height_mismatch + 1;
                    }
                }
            }
            Assert.True(height_mismatch == 0, "高度层不一致点 " + height_mismatch);

            for (int terrain_id = 1; terrain_id <= map.Terrain_Count; terrain_id = terrain_id + 1)
            {
                Assert.Equal(map.Get_Terrain_Key(terrain_id), model.Get_Terrain_Key(terrain_id));
                Assert.Equal(map.Get_Terrain_Atlas(terrain_id), model.Get_Terrain_Atlas(terrain_id));
                Assert.Equal(map.Get_Terrain_Cost(terrain_id), model.Get_Terrain_Cost(terrain_id));
                Assert.Equal(map.Get_Terrain_Buildable(terrain_id), model.Get_Terrain_Buildable(terrain_id));
            }
        }

        /// <summary>
        /// 小图拷贝——三层逐点对照与地形表转发，变值写在各层的奇偶槽位上（覆盖半字节 / 2 bit 打包路径）。
        /// </summary>
        [Fact]
        public void From_Small_Map_Should_Copy_All_Layers()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            int grass = map.Add_Terrain("grass", 0, 1000, true);
            int rock = map.Add_Terrain("rock", 1, 0, false);
            map.Set_Pass_Level(0, 0, Pass_Level.Block_Walk);
            map.Set_Pass_Level(5, 3, Pass_Level.Block_Fly);
            map.Set_Pass_Level(11, 7, Pass_Level.Block_Exist);
            map.Set_Terrain(0, 0, rock);
            map.Set_Terrain(1, 0, grass);
            map.Set_Terrain(2, 1, rock);
            map.Set_Vertex_Height(0, 0, 750);
            map.Set_Vertex_Height(1, 1, 1250);
            map.Set_Vertex_Height(3, 2, -500);

            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);
            Assert.Equal(2, model.Terrain_Count);
            Assert.Equal("grass", model.Get_Terrain_Key(grass));
            Assert.Equal("rock", model.Get_Terrain_Key(rock));
            Assert.Equal(0, model.Get_Terrain_Atlas(grass));
            Assert.Equal(1000, model.Get_Terrain_Cost(grass));
            Assert.True(model.Get_Terrain_Buildable(grass));
            Assert.False(model.Get_Terrain_Buildable(rock));

            for (int sy = 0; sy < map.Size_Y * I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                for (int sx = 0; sx < map.Size_X * I_Map.Sub_Per_Cell; sx = sx + 1)
                {
                    Assert.Equal(map.Get_Pass_Level(sx, sy), model.Get_Pass_Level(sx, sy));
                }
            }
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    Assert.Equal(map.Get_Terrain(gx, gy), model.Get_Terrain(gx, gy));
                }
            }
            for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
            {
                for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                {
                    Assert.Equal(map.Get_Vertex_Height(vx, vy), model.Get_Vertex_Height(vx, vy));
                }
            }
        }

        /// <summary>
        /// 边界校验——三层边界函数在边界内外各取一侧；越界读面回落值与 `I_Map` 一致。
        /// </summary>
        [Fact]
        public void Bounds_Should_Match_Read_Only_Map()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.True(model.Is_In_Grid(0, 0));
            Assert.True(model.Is_In_Grid(2, 1));
            Assert.False(model.Is_In_Grid(3, 1));
            Assert.False(model.Is_In_Grid(0, 2));
            Assert.False(model.Is_In_Grid(-1, 0));

            Assert.True(model.Is_In_Sub_Grid(0, 0));
            Assert.True(model.Is_In_Sub_Grid(11, 7));
            Assert.False(model.Is_In_Sub_Grid(12, 7));
            Assert.False(model.Is_In_Sub_Grid(0, 8));
            Assert.False(model.Is_In_Sub_Grid(-1, 0));

            Assert.True(model.Is_In_Vertex_Grid(0, 0));
            Assert.True(model.Is_In_Vertex_Grid(3, 2));
            Assert.False(model.Is_In_Vertex_Grid(4, 2));
            Assert.False(model.Is_In_Vertex_Grid(0, 3));
            Assert.False(model.Is_In_Vertex_Grid(-1, 0));

            Assert.Equal(Pass_Level.Block_Exist, model.Get_Pass_Level(-1, 0));
            Assert.Equal(map.Get_Pass_Level(-1, 0), model.Get_Pass_Level(-1, 0));
            Assert.Equal(map.Get_Pass_Level(12, 0), model.Get_Pass_Level(12, 0));
            Assert.Equal(0, model.Get_Terrain(3, 0));
            Assert.Equal(map.Get_Terrain(3, 0), model.Get_Terrain(3, 0));
            Assert.Equal(0, model.Get_Vertex_Height(4, 0));
            Assert.Equal(map.Get_Vertex_Height(4, 0), model.Get_Vertex_Height(4, 0));

            Assert.Equal(string.Empty, model.Get_Terrain_Key(0));
            Assert.Equal(string.Empty, model.Get_Terrain_Key(99));
            Assert.Equal(0, model.Get_Terrain_Atlas(99));
            Assert.Equal(0, model.Get_Terrain_Cost(99));
            Assert.False(model.Get_Terrain_Buildable(99));
        }

        /// <summary>
        /// 写面往返——`Set_Vertex_Height` 按 ÷250 向零截断量化，读回为量化后的千分位定点值。
        /// </summary>
        [Fact]
        public void Set_Vertex_Height_Should_Roundtrip_With_Quantization()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, 999));
            Assert.Equal(750, model.Get_Vertex_Height(1, 1));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, -999));
            Assert.Equal(-750, model.Get_Vertex_Height(1, 1));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(0, 0, 1250));
            Assert.Equal(1250, model.Get_Vertex_Height(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(3, 2, 0));
            Assert.Equal(0, model.Get_Vertex_Height(3, 2));

            Assert.Equal(0, model.Clamp_Count);
            Assert.Equal(0, model.Reject_Count);
            Assert.Equal(string.Empty, model.Last_Error);
        }

        /// <summary>
        /// 钳制——超出 ±32767 存储单位的值钳到界内并计数，仍写成功；邻槽位不动。
        /// </summary>
        [Fact]
        public void Set_Vertex_Height_Should_Clamp_And_Count()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Vertex_Height(1, 1, 500);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);
            int before = model.Get_Vertex_Height(0, 1);

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, int.MaxValue));
            Assert.Equal(32767 * 250, model.Get_Vertex_Height(1, 1));
            Assert.Equal(1, model.Clamp_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(before, model.Get_Vertex_Height(0, 1));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, int.MinValue));
            Assert.Equal(-32767 * 250, model.Get_Vertex_Height(1, 1));
            Assert.Equal(2, model.Clamp_Count);
            Assert.Equal(0, model.Reject_Count);
        }

        /// <summary>
        /// 越界拒绝——格点图外调用被拒并计数，不改任何槽位；正常写入清空诊断。
        /// </summary>
        [Fact]
        public void Set_Vertex_Height_Should_Reject_Out_Of_Grid()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Vertex_Height(0, 0, 750);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Vertex_Height(-1, 0, 1000));
            Assert.Equal(1, model.Reject_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Vertex_Height(4, 0, 1000));
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Vertex_Height(0, 3, 1000));
            Assert.Equal(3, model.Reject_Count);

            Assert.Equal(750, model.Get_Vertex_Height(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(0, 0, 1500));
            Assert.Equal(string.Empty, model.Last_Error);
            Assert.Equal(1500, model.Get_Vertex_Height(0, 0));
        }

        /// <summary>
        /// 邻槽位不动——改一个格点，其余全部格点值不变。
        /// </summary>
        [Fact]
        public void Set_Vertex_Height_Should_Not_Touch_Other_Slots()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Vertex_Height(0, 0, 250);
            map.Set_Vertex_Height(1, 1, 500);
            map.Set_Vertex_Height(2, 2, 750);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            int[] before = new int[(map.Size_X + 1) * (map.Size_Y + 1)];
            for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
            {
                for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                {
                    before[vy * (map.Size_X + 1) + vx] = model.Get_Vertex_Height(vx, vy);
                }
            }

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Vertex_Height(1, 1, 1000));

            for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
            {
                for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                {
                    if (vx == 1 && vy == 1)
                    {
                        Assert.Equal(1000, model.Get_Vertex_Height(vx, vy));
                        continue;
                    }
                    Assert.Equal(before[vy * (map.Size_X + 1) + vx], model.Get_Vertex_Height(vx, vy));
                }
            }
        }
        /// <summary>
        /// 通行写面往返——`Set_Pass_Level` 四个等级逐值写入并读回，计数与诊断保持干净。
        /// </summary>
        [Fact]
        public void Set_Pass_Level_Should_Roundtrip_All_Levels()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Block_Walk));
            Assert.Equal(Pass_Level.Block_Walk, model.Get_Pass_Level(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Block_Fly));
            Assert.Equal(Pass_Level.Block_Fly, model.Get_Pass_Level(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Block_Exist));
            Assert.Equal(Pass_Level.Block_Exist, model.Get_Pass_Level(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Pass_Free));
            Assert.Equal(Pass_Level.Pass_Free, model.Get_Pass_Level(0, 0));

            Assert.Equal(0, model.Reject_Count);
            Assert.Equal(0, model.Clamp_Count);
            Assert.Equal(string.Empty, model.Last_Error);
        }
        /// <summary>
        /// 邻槽位不动——改一个子格，同字节另三个 2 bit 与全部其余子格不变。
        /// </summary>
        [Fact]
        public void Set_Pass_Level_Should_Not_Touch_Other_Slots()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Pass_Level(0, 0, Pass_Level.Block_Walk);
            map.Set_Pass_Level(1, 0, Pass_Level.Block_Fly);
            map.Set_Pass_Level(2, 0, Pass_Level.Block_Exist);
            map.Set_Pass_Level(3, 0, Pass_Level.Block_Walk);
            map.Set_Pass_Level(4, 0, Pass_Level.Block_Fly);
            map.Set_Pass_Level(11, 7, Pass_Level.Block_Exist);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            int sub_nx = map.Size_X * I_Map.Sub_Per_Cell;
            int sub_ny = map.Size_Y * I_Map.Sub_Per_Cell;
            Pass_Level[] before = new Pass_Level[sub_nx * sub_ny];
            for (int sy = 0; sy < sub_ny; sy = sy + 1)
            {
                for (int sx = 0; sx < sub_nx; sx = sx + 1)
                {
                    before[sy * sub_nx + sx] = model.Get_Pass_Level(sx, sy);
                }
            }

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(1, 0, Pass_Level.Pass_Free));

            for (int sy = 0; sy < sub_ny; sy = sy + 1)
            {
                for (int sx = 0; sx < sub_nx; sx = sx + 1)
                {
                    if (sx == 1 && sy == 0)
                    {
                        Assert.Equal(Pass_Level.Pass_Free, model.Get_Pass_Level(sx, sy));
                        continue;
                    }
                    Assert.Equal(before[sy * sub_nx + sx], model.Get_Pass_Level(sx, sy));
                }
            }
        }
        /// <summary>
        /// 越界拒绝——子格图外调用被拒并计数，不改任何槽位；正常写入清空诊断。
        /// </summary>
        [Fact]
        public void Set_Pass_Level_Should_Reject_Out_Of_Sub_Grid()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Pass_Level(0, 0, Pass_Level.Block_Walk);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Pass_Level(-1, 0, Pass_Level.Pass_Free));
            Assert.Equal(1, model.Reject_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Pass_Level(12, 0, Pass_Level.Pass_Free));
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Pass_Level(0, 8, Pass_Level.Pass_Free));
            Assert.Equal(3, model.Reject_Count);

            Assert.Equal(Pass_Level.Block_Walk, model.Get_Pass_Level(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Pass_Free));
            Assert.Equal(string.Empty, model.Last_Error);
            Assert.Equal(Pass_Level.Pass_Free, model.Get_Pass_Level(0, 0));
        }
        /// <summary>
        /// 等级值域外拒绝——枚举强转出的非法值拒绝并计数，槽位保持原状。
        /// </summary>
        [Fact]
        public void Set_Pass_Level_Should_Reject_Invalid_Level()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Set_Pass_Level(0, 0, Pass_Level.Block_Walk);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Pass_Level(0, 0, (Pass_Level)4));
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Pass_Level(0, 0, (Pass_Level)(-1)));
            Assert.Equal(2, model.Reject_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(Pass_Level.Block_Walk, model.Get_Pass_Level(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Pass_Level(0, 0, Pass_Level.Block_Fly));
            Assert.Equal(string.Empty, model.Last_Error);
            Assert.Equal(Pass_Level.Block_Fly, model.Get_Pass_Level(0, 0));
        }
        /// <summary>
        /// 地形写面往返——`Set_Terrain` 逐值写入并读回（0 未铺设 · 1..Terrain_Count · 奇偶两列半字节）。
        /// </summary>
        [Fact]
        public void Set_Terrain_Should_Roundtrip_All_Values()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            int grass = map.Add_Terrain("grass", 0, 1000, true);
            int rock = map.Add_Terrain("rock", 1, 0, false);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(0, 0, rock));
            Assert.Equal(rock, model.Get_Terrain(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(1, 0, grass));
            Assert.Equal(grass, model.Get_Terrain(1, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(1, 0, 0));
            Assert.Equal(0, model.Get_Terrain(1, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(2, 1, rock));
            Assert.Equal(rock, model.Get_Terrain(2, 1));

            Assert.Equal(0, model.Reject_Count);
            Assert.Equal(0, model.Clamp_Count);
            Assert.Equal(string.Empty, model.Last_Error);
        }
        /// <summary>
        /// 邻槽位不动——改一个格，同字节另一半字节与全部其余格不变。
        /// </summary>
        [Fact]
        public void Set_Terrain_Should_Not_Touch_Other_Slots()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            int grass = map.Add_Terrain("grass", 0, 1000, true);
            int rock = map.Add_Terrain("rock", 1, 0, false);
            map.Set_Terrain(0, 0, rock);
            map.Set_Terrain(1, 0, grass);
            map.Set_Terrain(2, 1, rock);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            int[] before = new int[map.Size_X * map.Size_Y];
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    before[gy * map.Size_X + gx] = model.Get_Terrain(gx, gy);
                }
            }

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(0, 0, grass));

            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (gx == 0 && gy == 0)
                    {
                        Assert.Equal(grass, model.Get_Terrain(gx, gy));
                        continue;
                    }
                    Assert.Equal(before[gy * map.Size_X + gx], model.Get_Terrain(gx, gy));
                }
            }

            int[] before_odd = new int[map.Size_X * map.Size_Y];
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    before_odd[gy * map.Size_X + gx] = model.Get_Terrain(gx, gy);
                }
            }

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(1, 0, rock));

            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (gx == 1 && gy == 0)
                    {
                        Assert.Equal(rock, model.Get_Terrain(gx, gy));
                        continue;
                    }
                    Assert.Equal(before_odd[gy * map.Size_X + gx], model.Get_Terrain(gx, gy));
                }
            }
        }
        /// <summary>
        /// 越界拒绝——格图外调用被拒并计数，不改任何槽位；正常写入清空诊断。
        /// </summary>
        [Fact]
        public void Set_Terrain_Should_Reject_Out_Of_Grid()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            int grass = map.Add_Terrain("grass", 0, 1000, true);
            int rock = map.Add_Terrain("rock", 1, 0, false);
            map.Set_Terrain(0, 0, rock);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Terrain(-1, 0, grass));
            Assert.Equal(1, model.Reject_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Terrain(3, 0, grass));
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Terrain(0, 2, grass));
            Assert.Equal(3, model.Reject_Count);

            Assert.Equal(rock, model.Get_Terrain(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(0, 0, grass));
            Assert.Equal(string.Empty, model.Last_Error);
            Assert.Equal(grass, model.Get_Terrain(0, 0));
        }
        /// <summary>
        /// 地形编号值域外拒绝——负号与超出 Terrain_Count 的编号拒绝并计数，槽位保持原状。
        /// </summary>
        [Fact]
        public void Set_Terrain_Should_Reject_Out_Of_Range_Id()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            map.Add_Terrain("rock", 1, 0, false);
            map.Set_Terrain(0, 0, 2);
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(map);

            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Terrain(0, 0, -1));
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, model.Set_Terrain(0, 0, 3));
            Assert.Equal(2, model.Reject_Count);
            Assert.True(model.Last_Error.Length > 0);
            Assert.Equal(2, model.Get_Terrain(0, 0));

            Assert.Equal(ED_Map_Edit_Result.Edit_OK, model.Set_Terrain(0, 0, 1));
            Assert.Equal(string.Empty, model.Last_Error);
            Assert.Equal(1, model.Get_Terrain(0, 0));
        }
    }
}
