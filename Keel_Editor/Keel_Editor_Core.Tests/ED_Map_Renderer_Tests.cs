/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using System.Collections.Generic;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 地形渲染器（K99）冒烟——PNG 往返 · 地形色可辨 · 高度可辨 · debug 五层叠加。
    /// 图集取真实 `Assets/Terrain`（经 ED_Data_Locator 上溯定位）；地图用 KSM_Map_Local 小图（8 × 8）。
    /// </summary>
    public sealed class ED_Map_Renderer_Tests
    {
        /// <summary>
        /// 取地形图集目录——真实仓库资产。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private static string Get_Assets_Dir()
        {
            KRT_File_IO io = new KRT_File_IO();
            string? dir = ED_Data_Locator.Find_Terrain_Assets_Dir(io);
            Assert.NotNull(dir);
            return dir!;
        }

        /// <summary>
        /// 俯视相机——焦点原点 · 距离 12 m · 偏航 0 · 俯仰 85°。
        /// </summary>
        /// <returns>相机四参。</returns>
        private static ED_Camera_State Make_Top_Down_Camera()
        {
            ED_Camera_State camera = new ED_Camera_State();
            camera.Focus_X = 0;
            camera.Focus_Y = 0;
            camera.Distance = 12000;
            camera.Yaw = 0;
            camera.Pitch = 85000;
            return camera;
        }

        /// <summary>
        /// 造 8 × 8 测试地图——满铺 grass；with_rock 为真时右半铺 rock。
        /// </summary>
        /// <param name="with_rock">是否铺右半 rock。</param>
        /// <returns>小地图。</returns>
        private static KSM_Map_Local Make_Map(bool with_rock)
        {
            KSM_Map_Local map = new KSM_Map_Local(8, 8, 100000);
            int grass = map.Add_Terrain("grass", 0, 1000, true);
            int rock = map.Add_Terrain("rock", 1, 0, false);
            for (int gy = 0; gy < 8; gy = gy + 1)
            {
                for (int gx = 0; gx < 8; gx = gx + 1)
                {
                    int terrain = grass;
                    if (with_rock == true && gx >= 4)
                    {
                        terrain = rock;
                    }
                    map.Set_Terrain(gx, gy, terrain);
                }
            }
            return map;
        }

        /// <summary>
        /// 渲染单色地形——成功且像素含不透明（地形）与全透明（背景）两类；不透明像素等于地形色 × 0.70 明度。
        /// </summary>
        [Fact]
        public void Render_Should_Produce_Terrain_Color_And_Transparent_Background()
        {
            KRT_File_IO io = new KRT_File_IO();
            string assets = Get_Assets_Dir();
            KSM_Map_Local map = Make_Map(false);
            ED_Terrain_Color colors = ED_Terrain_Color.Build(map, assets, io, out string color_error);
            Assert.True(colors.Missing_Count == 0, color_error);
            byte red = 0;
            byte green = 0;
            byte blue = 0;
            Assert.True(colors.Try_Get(1, out red, out green, out blue));
            byte[] rgba = new byte[0];
            string error = string.Empty;
            ED_Render_Result result = ED_Map_Renderer.Render(map, null, null, Make_Top_Down_Camera(),
                32, 24, false, assets, io, out rgba, out error);
            Assert.Equal(ED_Render_Result.Render_OK, result);
            Assert.True(rgba.Length == 32 * 24 * 4);
            byte expect_red = (byte)(red * ED_Map_Renderer.Height_Bright_Min);
            byte expect_green = (byte)(green * ED_Map_Renderer.Height_Bright_Min);
            byte expect_blue = (byte)(blue * ED_Map_Renderer.Height_Bright_Min);
            int opaque = 0;
            int transparent = 0;
            int matched = 0;
            for (int i = 0; i < 32 * 24; i = i + 1)
            {
                int offset = i * 4;
                if (rgba[offset + 3] == 0)
                {
                    transparent = transparent + 1;
                    continue;
                }
                opaque = opaque + 1;
                if (rgba[offset] == expect_red && rgba[offset + 1] == expect_green && rgba[offset + 2] == expect_blue)
                {
                    matched = matched + 1;
                }
            }
            Assert.True(opaque > 0, "无地形像素");
            Assert.True(transparent > 0, "无透明背景像素");
            Assert.True(matched > 0, "无地形色像素（期望 " + expect_red + "," + expect_green + "," + expect_blue + "）");
        }

        /// <summary>
        /// 地形色可辨——左半 grass 右半 rock，两种地形色的像素同时出现。
        /// </summary>
        [Fact]
        public void Render_Should_Distinguish_Terrain_Colors()
        {
            KRT_File_IO io = new KRT_File_IO();
            string assets = Get_Assets_Dir();
            KSM_Map_Local map = Make_Map(true);
            ED_Terrain_Color colors = ED_Terrain_Color.Build(map, assets, io, out string color_error);
            Assert.True(colors.Missing_Count == 0, color_error);
            byte[] rgba = new byte[0];
            string error = string.Empty;
            ED_Render_Result result = ED_Map_Renderer.Render(map, null, null, Make_Top_Down_Camera(),
                32, 24, false, assets, io, out rgba, out error);
            Assert.Equal(ED_Render_Result.Render_OK, result);
            byte[] grass = new byte[3];
            byte[] rock = new byte[3];
            Assert.True(colors.Try_Get(1, out grass[0], out grass[1], out grass[2]));
            Assert.True(colors.Try_Get(2, out rock[0], out rock[1], out rock[2]));
            bool grass_seen = false;
            bool rock_seen = false;
            for (int i = 0; i < 32 * 24; i = i + 1)
            {
                int offset = i * 4;
                if (rgba[offset + 3] != 255)
                {
                    continue;
                }
                if (rgba[offset] == (byte)(grass[0] * ED_Map_Renderer.Height_Bright_Min)
                    && rgba[offset + 1] == (byte)(grass[1] * ED_Map_Renderer.Height_Bright_Min)
                    && rgba[offset + 2] == (byte)(grass[2] * ED_Map_Renderer.Height_Bright_Min))
                {
                    grass_seen = true;
                }
                if (rgba[offset] == (byte)(rock[0] * ED_Map_Renderer.Height_Bright_Min)
                    && rgba[offset + 1] == (byte)(rock[1] * ED_Map_Renderer.Height_Bright_Min)
                    && rgba[offset + 2] == (byte)(rock[2] * ED_Map_Renderer.Height_Bright_Min))
                {
                    rock_seen = true;
                }
            }
            Assert.True(grass_seen, "未见 grass 色像素");
            Assert.True(rock_seen, "未见 rock 色像素");
        }

        /// <summary>
        /// 高度可辨——沿 X 向的斜坡（0..200000 高度）出多于一种明度的像素；平地只有一种。
        /// </summary>
        [Fact]
        public void Render_Should_Distinguish_Heights()
        {
            KRT_File_IO io = new KRT_File_IO();
            string assets = Get_Assets_Dir();
            KSM_Map_Local flat = Make_Map(false);
            HashSet<int> flat_colors = Render_Color_Set(flat, assets, io);
            Assert.True(flat_colors.Count == 1, "平地明色种数 " + flat_colors.Count);
            KSM_Map_Local sloped = Make_Map(false);
            for (int vy = 0; vy <= 8; vy = vy + 1)
            {
                for (int vx = 0; vx <= 8; vx = vx + 1)
                {
                    sloped.Set_Vertex_Height(vx, vy, vx * 25000);
                }
            }
            HashSet<int> sloped_colors = Render_Color_Set(sloped, assets, io);
            Assert.True(sloped_colors.Count > 1, "斜坡明色种数 " + sloped_colors.Count);
        }

        /// <summary>
        /// debug 五层——开 debug 时出现紫色阻挡格像素（B &gt; G 且 R &gt; G）；关 debug 时没有。
        /// </summary>
        [Fact]
        public void Render_Debug_Should_Add_Wireframe_Pixels()
        {
            KRT_File_IO io = new KRT_File_IO();
            string assets = Get_Assets_Dir();
            KSM_Map_Local map = Make_Map(false);
            for (int gy = 2; gy <= 6; gy = gy + 1)
            {
                for (int gx = 2; gx <= 6; gx = gx + 1)
                {
                    for (int sy = 0; sy < 4; sy = sy + 1)
                    {
                        for (int sx = 0; sx < 4; sx = sx + 1)
                        {
                            map.Set_Pass_Level(gx * 4 + sx, gy * 4 + sy, Pass_Level.Block_Walk);
                        }
                    }
                }
            }
            byte[] plain = new byte[0];
            string error = string.Empty;
            ED_Render_Result plain_result = ED_Map_Renderer.Render(map, null, null, Make_Top_Down_Camera(),
                64, 48, false, assets, io, out plain, out error);
            Assert.Equal(ED_Render_Result.Render_OK, plain_result);
            byte[] debugged = new byte[0];
            ED_Render_Result debug_result = ED_Map_Renderer.Render(map, null, null, Make_Top_Down_Camera(),
                64, 48, true, assets, io, out debugged, out error);
            Assert.Equal(ED_Render_Result.Render_OK, debug_result);
            int diff = 0;
            int purple = 0;
            for (int i = 0; i < 64 * 48; i = i + 1)
            {
                int offset = i * 4;
                if (plain[offset] != debugged[offset] || plain[offset + 1] != debugged[offset + 1]
                    || plain[offset + 2] != debugged[offset + 2])
                {
                    diff = diff + 1;
                }
                if (debugged[offset + 2] > debugged[offset + 1] && debugged[offset] > debugged[offset + 1])
                {
                    purple = purple + 1;
                }
            }
            Assert.True(diff > 0, "debug 开与关像素相同");
            Assert.True(purple > 0, "未见紫色阻挡格像素");
        }

        /// <summary>
        /// 渲染小图并收集不透明像素的去重 RGB 集合。
        /// </summary>
        /// <param name="map">地图。</param>
        /// <param name="assets">图集目录。</param>
        /// <param name="io">文件 IO。</param>
        /// <returns>去重 RGB 集合（每项 = R &lt;&lt; 16 | G &lt;&lt; 8 | B）。</returns>
        private static HashSet<int> Render_Color_Set(I_Map map, string assets, I_File_IO io)
        {
            byte[] rgba = new byte[0];
            string error = string.Empty;
            ED_Render_Result result = ED_Map_Renderer.Render(map, null, null, Make_Top_Down_Camera(),
                32, 24, false, assets, io, out rgba, out error);
            Assert.Equal(ED_Render_Result.Render_OK, result);
            HashSet<int> colors = new HashSet<int>();
            for (int i = 0; i < 32 * 24; i = i + 1)
            {
                int offset = i * 4;
                if (rgba[offset + 3] == 0)
                {
                    continue;
                }
                colors.Add((rgba[offset] << 16) | (rgba[offset + 1] << 8) | rgba[offset + 2]);
            }
            return colors;
        }

        /// <summary>
        /// debug 逐实例层——假实体集 + 假装饰物集（中心 1 实例）：开 debug 后半径盘 / 高度柱 / 点击盒线框出像素。
        /// </summary>
        [Fact]
        public void Render_Debug_With_Instance_Should_Draw_Instance_Layers()
        {
            KRT_File_IO io = new KRT_File_IO();
            string assets = Get_Assets_Dir();
            KSM_Map_Local map = Make_Map(false);
            ED_Camera_State camera = new ED_Camera_State();
            camera.Focus_X = 0;
            camera.Focus_Y = 0;
            camera.Distance = 12000;
            camera.Yaw = 0;
            camera.Pitch = 30000;
            byte[] without = new byte[0];
            string error = string.Empty;
            ED_Render_Result without_result = ED_Map_Renderer.Render(map, null, null, camera,
                64, 48, true, assets, io, out without, out error);
            Assert.Equal(ED_Render_Result.Render_OK, without_result);
            Fake_Entity_Set entity_set = new Fake_Entity_Set();
            Fake_Deco_Set deco_set = new Fake_Deco_Set();
            byte[] with = new byte[0];
            ED_Render_Result with_result = ED_Map_Renderer.Render(map, entity_set, deco_set, camera,
                64, 48, true, assets, io, out with, out error);
            Assert.Equal(ED_Render_Result.Render_OK, with_result);
            int diff = 0;
            int reddish = 0;
            int bluish = 0;
            for (int i = 0; i < 64 * 48; i = i + 1)
            {
                int offset = i * 4;
                if (without[offset] != with[offset] || without[offset + 1] != with[offset + 1]
                    || without[offset + 2] != with[offset + 2])
                {
                    diff = diff + 1;
                }
                if (with[offset] > 150 && with[offset + 1] < 80 && with[offset + 2] < 80)
                {
                    reddish = reddish + 1;
                }
                if (with[offset + 2] > with[offset])
                {
                    bluish = bluish + 1;
                }
            }
            Assert.True(diff > 0, "逐实例 debug 层无像素");
            Assert.True(reddish > 0, "未见红色点击盒像素 · diff=" + diff + " bluish=" + bluish);
            Assert.True(bluish > 0, "未见蓝色半径盘像素 · diff=" + diff + " reddish=" + reddish);
        }

        /// <summary>
        /// 假实体集——只实现 debug 层读的参数面：类型 1 的 radius / height / pick_radius / pick_height / pick_shape。
        /// </summary>
        private sealed class Fake_Entity_Set : I_Entity_Set
        {
            /// <summary>
            /// 类型数。
            /// </summary>
            public int Type_Count { get { return 1; } }

            /// <summary>
            /// 资产数。
            /// </summary>
            public int Asset_Count { get { return 0; } }

            /// <summary>
            /// 类型号水位。
            /// </summary>
            public int Next_Type_Id { get { return 2; } }

            /// <summary>
            /// 指纹。
            /// </summary>
            public string Hash { get { return string.Empty; } }

            /// <summary>
            /// 装载诊断。
            /// </summary>
            public string Last_Error { get { return string.Empty; } }

            /// <summary>
            /// 按类型键取类型号。
            /// </summary>
            /// <param name="type_key">类型键。</param>
            /// <returns>类型号。</returns>
            public int Find_Type(string type_key)
            {
                if (string.Equals(type_key, "fake_tree", System.StringComparison.Ordinal) == true)
                {
                    return 1;
                }
                return 0;
            }

            /// <summary>
            /// 取类型键。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <returns>类型键。</returns>
            public string Get_Type_Key(int type_id)
            {
                if (type_id == 1)
                {
                    return "fake_tree";
                }
                return string.Empty;
            }

            /// <summary>
            /// 取类别。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <returns>类别。</returns>
            public Entity_Category Get_Category(int type_id)
            {
                return Entity_Category.Deco;
            }

            /// <summary>
            /// 取资产号。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <returns>资产号。</returns>
            public int Get_Asset_Id(int type_id)
            {
                return 0;
            }

            /// <summary>
            /// 按序号取资产号。
            /// </summary>
            /// <param name="index">资产序号。</param>
            /// <returns>资产号。</returns>
            public int Get_Asset_Id_At(int index)
            {
                return 0;
            }

            /// <summary>
            /// 取资产键。
            /// </summary>
            /// <param name="asset_id">资产号。</param>
            /// <returns>资产键。</returns>
            public string Get_Asset_Key(int asset_id)
            {
                return string.Empty;
            }

            /// <summary>
            /// 取资产资源路径。
            /// </summary>
            /// <param name="asset_id">资产号。</param>
            /// <returns>资源路径。</returns>
            public string Get_Asset_Path(int asset_id)
            {
                return string.Empty;
            }

            /// <summary>
            /// 取参数个数。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <returns>参数个数。</returns>
            public int Get_Param_Count(int type_id)
            {
                return 5;
            }

            /// <summary>
            /// 按序号取参数键。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="index">参数序号。</param>
            /// <returns>参数键。</returns>
            public string Get_Param_Key(int type_id, int index)
            {
                return string.Empty;
            }

            /// <summary>
            /// 按序号取参数类型字符。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="index">参数序号。</param>
            /// <returns>类型字符。</returns>
            public string Get_Param_Kind(int type_id, int index)
            {
                return string.Empty;
            }

            /// <summary>
            /// 参数是否存在。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="param_key">参数键。</param>
            /// <returns>存在返回 true。</returns>
            public bool Has_Param(int type_id, string param_key)
            {
                return true;
            }

            /// <summary>
            /// 取 long 参数。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="param_key">参数键。</param>
            /// <returns>值。</returns>
            public long Get_Long(int type_id, string param_key)
            {
                if (string.Equals(param_key, "radius", System.StringComparison.Ordinal) == true)
                {
                    return 200000;
                }
                if (string.Equals(param_key, "height", System.StringComparison.Ordinal) == true)
                {
                    return 300000;
                }
                return 0;
            }

            /// <summary>
            /// 取 int 参数——pick_radius / pick_height（实体数据集里声明为 `i` 类）。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="param_key">参数键。</param>
            /// <returns>值。</returns>
            public int Get_Int(int type_id, string param_key)
            {
                if (string.Equals(param_key, "pick_radius", System.StringComparison.Ordinal) == true)
                {
                    return 200000;
                }
                if (string.Equals(param_key, "pick_height", System.StringComparison.Ordinal) == true)
                {
                    return 300000;
                }
                return 0;
            }

            /// <summary>
            /// 取 bool 参数——pick_shape 方柱。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="param_key">参数键。</param>
            /// <returns>值。</returns>
            public bool Get_Bool(int type_id, string param_key)
            {
                return false;
            }

            /// <summary>
            /// 取 string 参数。
            /// </summary>
            /// <param name="type_id">类型号。</param>
            /// <param name="param_key">参数键。</param>
            /// <returns>值。</returns>
            public string Get_Str(int type_id, string param_key)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 假装饰物集——中心 1 个实例（X / Y = 4 m · Z = 0 · 缩放 1000）。
        /// </summary>
        private sealed class Fake_Deco_Set : I_Deco_Set
        {
            /// <summary>
            /// 实例数。
            /// </summary>
            public int Count { get { return 1; } }

            /// <summary>
            /// 装载诊断。
            /// </summary>
            public string Last_Error { get { return string.Empty; } }

            /// <summary>
            /// 按序号取实例。
            /// </summary>
            /// <param name="index">实例序号。</param>
            /// <returns>实例。</returns>
            public Deco_Instance? Get_Instance(int index)
            {
                if (index != 0)
                {
                    return null;
                }
                return new Deco_Instance(1, 400000, 400000, 0, 0, 1000);
            }
        }
    }
}

*/
