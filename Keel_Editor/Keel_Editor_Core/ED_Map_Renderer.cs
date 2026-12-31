/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using System;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// CLI 地形渲染器（K99）——相机四参（<see cref="ED_Camera_State"/>）→ 地形 RGBA8 像素缓冲。
    /// 纯 CPU 光栅（零 Godot · 零引擎渲染器）：地形色 = 图集满铺片平均色（<see cref="ED_Terrain_Color"/>）·
    /// 高度可辨 = 明度调制（0.70 + 0.50 × 归一高度）· debug 开 = 编辑器 debug 五层线框一并渲染。
    /// 坐标口径同编辑器 GUI（EDG_World / EDG_Debug_Shapes）：1 m = 1 世界单位 · 地图中心 = 原点 ·
    /// 高度 × Height_Visual_Scale · 无地形处像素 alpha 0（透明）。
    /// </summary>
    public static class ED_Map_Renderer
    {
        /// <summary>
        /// 千分位定点每米——同 EDG_World.Fixed_Per_Unit。
        /// </summary>
        public const double Fixed_Per_Unit = 100000.0;

        /// <summary>
        /// 高度可视放大系数——同 EDG_World.Height_Visual_Scale。
        /// </summary>
        public const double Height_Visual_Scale = 2.0;

        /// <summary>
        /// 垂直视场角（度）——Godot Camera3D 缺省 75°（GUI 未显式设）。
        /// </summary>
        public const double Fov_Degree = 75.0;

        /// <summary>
        /// 近平面（米）——投影距离不超过此值的顶点裁掉。
        /// </summary>
        public const double Near_Plane = 0.05;

        /// <summary>
        /// debug 层离地抬升（米）——同 EDG_Debug_Shapes.Debug_Lift。
        /// </summary>
        public const double Debug_Lift = 0.1;

        /// <summary>
        /// 半径盘额外抬升（米）——同 EDG_Debug_Shapes.Radius_Lift。
        /// </summary>
        public const double Radius_Lift = 0.04;

        /// <summary>
        /// 高度立柱半径（米）——同 EDG_Debug_Shapes.Pole_Radius（CLI 以 1 px 线代柱）。
        /// </summary>
        public const double Pole_Radius = 0.02;

        /// <summary>
        /// 面层 alpha——同 EDG_Debug_Shapes.Layer_Alpha（阻挡格面 / 半径盘 / 高度柱）。
        /// </summary>
        public const double Layer_Alpha = 0.55;

        /// <summary>
        /// 高度明度下限——归一高度 0 处的亮度系数。
        /// </summary>
        public const double Height_Bright_Min = 0.70;

        /// <summary>
        /// 高度明度跨度——归一高度 1 处加此量（亮度区间 0.70..1.20）。
        /// </summary>
        public const double Height_Bright_Range = 0.50;

        /// <summary>
        /// 点击盒圆柱圆周分段数——同 EDG_Debug_Shapes.Pick_Circle_Segments。
        /// </summary>
        public const int Pick_Circle_Segments = 24;

        /// <summary>
        /// 输出边长上限（像素）——超过即拒（防失控内存）。
        /// </summary>
        public const int Render_Size_Max = 4096;

        /// <summary>
        /// 方块四角符号表——(X, Z) 交替：(-1,-1) (1,-1) (1,1) (-1,1)。
        /// </summary>
        private static readonly double[] Pick_Box_Corners = new double[] { -1.0, -1.0, 1.0, -1.0, 1.0, 1.0, -1.0, 1.0 };

        /// <summary>
        /// 渲染入口——相机四参 + 尺寸 + debug 开关 → RGBA8 像素缓冲（不做 PNG 编码与写盘，归 ED_Png_Writer）。
        /// </summary>
        /// <param name="map">地图契约（地形 / 通行 / 顶点高度）。</param>
        /// <param name="entity_set">实体数据集（debug 层取类型参数；debug 关可为 null）。</param>
        /// <param name="deco_set">装饰物集合（debug 层逐实例用；debug 关可为 null）。</param>
        /// <param name="camera">相机四参（ED_Camera_State · 先钳制）。</param>
        /// <param name="width">输出宽（像素）。</param>
        /// <param name="height">输出高（像素）。</param>
        /// <param name="debug">true = 叠加 debug 五层线框；false = 纯地形画面。</param>
        /// <param name="assets_dir">地形图集目录（ED_Terrain_Color 读地形色用）。</param>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="rgba">输出：RGBA8 像素缓冲（行主序）。</param>
        /// <param name="error">失败原因；成功时为告警文本（地形色缺失等）；无告警时为空串。</param>
        /// <returns>结果码。</returns>
        public static ED_Render_Result Render(
            I_Map map, I_Entity_Set? entity_set, I_Deco_Set? deco_set,
            ED_Camera_State camera, int width, int height, bool debug,
            string assets_dir, I_File_IO io,
            out byte[] rgba, out string error)
        {
            rgba = new byte[0];
            error = string.Empty;
            if (map == null)
            {
                error = "渲染失败 ｜ 地图为空";
                return ED_Render_Result.Render_Rejected;
            }
            if (io == null)
            {
                error = "渲染失败 ｜ 文件 IO 为空";
                return ED_Render_Result.Render_Rejected;
            }
            if (width <= 0 || height <= 0 || width > Render_Size_Max || height > Render_Size_Max)
            {
                error = "渲染失败 ｜ 尺寸非法 ｜ " + width + "×" + height + "（边长 1.." + Render_Size_Max + "）";
                return ED_Render_Result.Render_Rejected;
            }
            // [段1] 地形基色表
            string color_notice = string.Empty;
            ED_Terrain_Color colors = ED_Terrain_Color.Build(map, assets_dir, io, out color_notice);
            if (map.Terrain_Count > 0 && colors.Missing_Count >= map.Terrain_Count)
            {
                error = "渲染失败 ｜ 无可用地形色 ｜ " + color_notice;
                return ED_Render_Result.Render_Rejected;
            }
            // [段2] 相机坐标系与缓冲
            ED_Camera_State clamped = camera;
            ED_Camera_State.Clamp(ref clamped);
            Render_Frame frame = Build_Frame(clamped, width, height);
            double cell = map.Cell_Size / Fixed_Per_Unit;
            double half_x = map.Size_X * cell * 0.5;
            double half_y = map.Size_Y * cell * 0.5;
            double[] depth = new double[width * height];
            byte[] pixels = new byte[width * height * 4];
            // [段3] 地形本体
            Screen_Point[] vertices = Build_Vertices(map, frame, cell, half_x, half_y);
            Render_Terrain(map, colors, vertices, width, height, depth, pixels);
            // [段4] debug 五层
            if (debug == true)
            {
                Render_Debug(map, entity_set, deco_set, frame, cell, half_x, half_y, depth, pixels);
            }
            rgba = pixels;
            error = color_notice;
            return ED_Render_Result.Render_OK;
        }

        /// <summary>
        /// 建相机坐标系——眼位（米）+ 前 / 右 / 上三单位向量 + 投影缩放（垂直 FOV 75°）。
        /// </summary>
        /// <param name="camera">相机四参。</param>
        /// <param name="width">输出宽（像素）。</param>
        /// <param name="height">输出高（像素）。</param>
        /// <returns>相机坐标系。</returns>
        private static Render_Frame Build_Frame(ED_Camera_State camera, int width, int height)
        {
            ED_Camera_Pose pose = ED_Camera_Math.Get_Pose(camera);
            Render_Frame frame = new Render_Frame();
            frame.Eye_X = pose.Eye_X / 1000.0;
            frame.Eye_Y = pose.Eye_Y / 1000.0;
            frame.Eye_Z = pose.Eye_Z / 1000.0;
            double forward_x = pose.Forward_X / 1000.0;
            double forward_y = pose.Forward_Y / 1000.0;
            double forward_z = pose.Forward_Z / 1000.0;
            double forward_length = Math.Sqrt(forward_x * forward_x + forward_y * forward_y + forward_z * forward_z);
            if (forward_length <= 0.0)
            {
                forward_length = 1.0;
            }
            forward_x = forward_x / forward_length;
            forward_y = forward_y / forward_length;
            forward_z = forward_z / forward_length;
            frame.Forward_X = forward_x;
            frame.Forward_Y = forward_y;
            frame.Forward_Z = forward_z;
            // [段1] 右向量 = 前 × 世界上(0,1,0) = (-fz, 0, fx) 归一
            double right_x = -forward_z;
            double right_z = forward_x;
            double right_length = Math.Sqrt(right_x * right_x + right_z * right_z);
            if (right_length <= 0.0)
            {
                right_x = 1.0;
                right_z = 0.0;
                right_length = 1.0;
            }
            right_x = right_x / right_length;
            right_z = right_z / right_length;
            frame.Right_X = right_x;
            frame.Right_Y = 0.0;
            frame.Right_Z = right_z;
            // [段2] 上向量 = 右 × 前
            frame.Up_X = frame.Right_Y * forward_z - frame.Right_Z * forward_y;
            frame.Up_Y = frame.Right_Z * forward_x - frame.Right_X * forward_z;
            frame.Up_Z = frame.Right_X * forward_y - frame.Right_Y * forward_x;
            // [段3] 投影缩放（垂直 FOV 固定）
            double half_fov = Fov_Degree * 0.5 * Math.PI / 180.0;
            double tan_half = Math.Tan(half_fov);
            double aspect = (double)width / (double)height;
            frame.Scale_Y = 1.0 / tan_half;
            frame.Scale_X = 1.0 / (tan_half * aspect);
            frame.Width = width;
            frame.Height = height;
            return frame;
        }

        /// <summary>
        /// 世界坐标 → 屏幕坐标与深度倒数（1/z）——深度不超过 Near_Plane 返回 false。
        /// </summary>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="world_x">世界 X（米）。</param>
        /// <param name="world_y">世界高度（米）。</param>
        /// <param name="world_z">世界 Z（米 · 对应地图 Y 轴）。</param>
        /// <param name="screen_x">输出：屏幕 X（像素）。</param>
        /// <param name="screen_y">输出：屏幕 Y（像素）。</param>
        /// <param name="w">输出：深度倒数 1/z（大者近）。</param>
        /// <returns>在近平面以内返回 true。</returns>
        private static bool Project(Render_Frame frame, double world_x, double world_y, double world_z,
            out double screen_x, out double screen_y, out double w)
        {
            double dx = world_x - frame.Eye_X;
            double dy = world_y - frame.Eye_Y;
            double dz = world_z - frame.Eye_Z;
            double cz = dx * frame.Forward_X + dy * frame.Forward_Y + dz * frame.Forward_Z;
            if (cz <= Near_Plane)
            {
                screen_x = 0.0;
                screen_y = 0.0;
                w = 0.0;
                return false;
            }
            double cx = dx * frame.Right_X + dy * frame.Right_Y + dz * frame.Right_Z;
            double cy = dx * frame.Up_X + dy * frame.Up_Y + dz * frame.Up_Z;
            double inv = 1.0 / cz;
            double ndc_x = cx * inv * frame.Scale_X;
            double ndc_y = cy * inv * frame.Scale_Y;
            screen_x = (ndc_x * 0.5 + 0.5) * frame.Width;
            screen_y = (0.5 - ndc_y * 0.5) * frame.Height;
            w = inv;
            return true;
        }

        /// <summary>
        /// 造一个屏幕顶点——投影失败（近平面外）时 W = 0（后续按无效跳过）。
        /// </summary>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="world_x">世界 X（米）。</param>
        /// <param name="world_y">世界高度（米）。</param>
        /// <param name="world_z">世界 Z（米）。</param>
        /// <param name="shade">明度系数（1.0 = 原色）。</param>
        /// <returns>屏幕顶点。</returns>
        private static Screen_Point Make_Point(Render_Frame frame, double world_x, double world_y, double world_z, double shade)
        {
            Screen_Point point = new Screen_Point();
            double screen_x = 0.0;
            double screen_y = 0.0;
            double w = 0.0;
            point.Shade = shade;
            if (Project(frame, world_x, world_y, world_z, out screen_x, out screen_y, out w) == false)
            {
                point.W = 0.0;
                return point;
            }
            point.X = screen_x;
            point.Y = screen_y;
            point.W = w;
            return point;
        }

        /// <summary>
        /// 建全部格点（Size_X+1 × Size_Y+1）的屏幕顶点——投影 + 明度（高度现扫全图取域）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <returns>顶点数组（行主序 · 下标 vy × (Size_X+1) + vx）。</returns>
        private static Screen_Point[] Build_Vertices(I_Map map, Render_Frame frame, double cell, double half_x, double half_y)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int stride = size_x + 1;
            Screen_Point[] vertices = new Screen_Point[stride * (size_y + 1)];
            // [段1] 高度域——现扫全图（不写死）
            int h_min = int.MaxValue;
            int h_max = int.MinValue;
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int h = map.Get_Vertex_Height(vx, vy);
                    if (h < h_min)
                    {
                        h_min = h;
                    }
                    if (h > h_max)
                    {
                        h_max = h;
                    }
                }
            }
            double span = (double)(h_max - h_min);
            if (span <= 0.0)
            {
                span = 1.0;
            }
            // [段2] 顶点投影 + 归一明度
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int h = map.Get_Vertex_Height(vx, vy);
                    double wx = vx * cell - half_x;
                    double wz = vy * cell - half_y;
                    double wy = (double)h / Fixed_Per_Unit * Height_Visual_Scale;
                    double shade = Height_Bright_Min + Height_Bright_Range * ((double)(h - h_min) / span);
                    vertices[vy * stride + vx] = Make_Point(frame, wx, wy, wz, shade);
                }
            }
            return vertices;
        }

        /// <summary>
        /// 地形本体光栅——逐格两三角形（p00,p10,p11 / p00,p11,p01），色 = 地形色 × 顶点明度（Gouraud）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="colors">地形基色表。</param>
        /// <param name="vertices">格点屏幕顶点。</param>
        /// <param name="width">输出宽。</param>
        /// <param name="height">输出高。</param>
        /// <param name="depth">深度缓冲（1/z）。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Render_Terrain(I_Map map, ED_Terrain_Color colors, Screen_Point[] vertices,
            int width, int height, double[] depth, byte[] pixels)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int stride = size_x + 1;
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int terrain_id = map.Get_Terrain(gx, gy);
                    if (terrain_id <= 0)
                    {
                        continue;
                    }
                    byte red = 0;
                    byte green = 0;
                    byte blue = 0;
                    if (colors.Try_Get(terrain_id, out red, out green, out blue) == false)
                    {
                        continue;
                    }
                    Screen_Point p00 = vertices[gy * stride + gx];
                    Screen_Point p10 = vertices[gy * stride + gx + 1];
                    Screen_Point p01 = vertices[(gy + 1) * stride + gx];
                    Screen_Point p11 = vertices[(gy + 1) * stride + gx + 1];
                    if (p00.W > 0.0 && p10.W > 0.0 && p11.W > 0.0)
                    {
                        Fill_Triangle(depth, pixels, width, height, p00, p10, p11, red, green, blue, true, 1.0);
                    }
                    if (p00.W > 0.0 && p11.W > 0.0 && p01.W > 0.0)
                    {
                        Fill_Triangle(depth, pixels, width, height, p00, p11, p01, red, green, blue, true, 1.0);
                    }
                }
            }
        }

        /// <summary>
        /// 填充三角形——重心坐标 + 1/z 深度测试 + 顶点明度插值；写深度 / 混合由开关控制。
        /// </summary>
        /// <param name="depth">深度缓冲（1/z · 大者近）。</param>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="width">输出宽。</param>
        /// <param name="height">输出高。</param>
        /// <param name="a">顶点 A。</param>
        /// <param name="b">顶点 B。</param>
        /// <param name="c">顶点 C。</param>
        /// <param name="red">基色红。</param>
        /// <param name="green">基色绿。</param>
        /// <param name="blue">基色蓝。</param>
        /// <param name="write_depth">true = 通过深度测试后写深度（地形本体）；false = 只测不写（debug 层）。</param>
        /// <param name="alpha">透明度（1.0 = 不透明替换）。</param>
        private static void Fill_Triangle(double[] depth, byte[] pixels, int width, int height,
            Screen_Point a, Screen_Point b, Screen_Point c,
            double red, double green, double blue, bool write_depth, double alpha)
        {
            double denom = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (denom == 0.0)
            {
                return;
            }
            // [段1] 屏幕包围盒裁剪
            double min_x = a.X;
            double max_x = a.X;
            if (b.X < min_x)
            {
                min_x = b.X;
            }
            if (b.X > max_x)
            {
                max_x = b.X;
            }
            if (c.X < min_x)
            {
                min_x = c.X;
            }
            if (c.X > max_x)
            {
                max_x = c.X;
            }
            double min_y = a.Y;
            double max_y = a.Y;
            if (b.Y < min_y)
            {
                min_y = b.Y;
            }
            if (b.Y > max_y)
            {
                max_y = b.Y;
            }
            if (c.Y < min_y)
            {
                min_y = c.Y;
            }
            if (c.Y > max_y)
            {
                max_y = c.Y;
            }
            int from_x = (int)Math.Floor(min_x);
            if (from_x < 0)
            {
                from_x = 0;
            }
            int to_x = (int)Math.Ceiling(max_x);
            if (to_x > width - 1)
            {
                to_x = width - 1;
            }
            int from_y = (int)Math.Floor(min_y);
            if (from_y < 0)
            {
                from_y = 0;
            }
            int to_y = (int)Math.Ceiling(max_y);
            if (to_y > height - 1)
            {
                to_y = height - 1;
            }
            if (from_x > to_x || from_y > to_y)
            {
                return;
            }
            // [段2] 逐像素重心坐标 + 深度测试 + 明度插值
            double inv = 1.0 / denom;
            for (int py = from_y; py <= to_y; py = py + 1)
            {
                double cy = py + 0.5;
                for (int px = from_x; px <= to_x; px = px + 1)
                {
                    double cx = px + 0.5;
                    double wa = ((b.Y - c.Y) * (cx - c.X) + (c.X - b.X) * (cy - c.Y)) * inv;
                    double wb = ((c.Y - a.Y) * (cx - c.X) + (a.X - c.X) * (cy - c.Y)) * inv;
                    double wc = 1.0 - wa - wb;
                    if (wa < 0.0 || wb < 0.0 || wc < 0.0)
                    {
                        continue;
                    }
                    double wz = wa * a.W + wb * b.W + wc * c.W;
                    int index = py * width + px;
                    if (wz <= depth[index])
                    {
                        continue;
                    }
                    double shade = wa * a.Shade + wb * b.Shade + wc * c.Shade;
                    double pr = red * shade;
                    if (pr > 255.0)
                    {
                        pr = 255.0;
                    }
                    double pg = green * shade;
                    if (pg > 255.0)
                    {
                        pg = 255.0;
                    }
                    double pb = blue * shade;
                    if (pb > 255.0)
                    {
                        pb = 255.0;
                    }
                    if (write_depth == true)
                    {
                        depth[index] = wz;
                    }
                    Composite_Pixel(pixels, index, pr, pg, pb, alpha);
                }
            }
        }

        /// <summary>
        /// 像素合成——alpha ≥ 1 直接替换；否则按直通 alpha 合成（透明的背景视为 alpha 0）。
        /// </summary>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="index">像素下标。</param>
        /// <param name="red">源红。</param>
        /// <param name="green">源绿。</param>
        /// <param name="blue">源蓝。</param>
        /// <param name="alpha">源 alpha。</param>
        private static void Composite_Pixel(byte[] pixels, int index, double red, double green, double blue, double alpha)
        {
            int offset = index * 4;
            if (alpha >= 1.0)
            {
                pixels[offset] = (byte)red;
                pixels[offset + 1] = (byte)green;
                pixels[offset + 2] = (byte)blue;
                pixels[offset + 3] = 255;
                return;
            }
            double dest_alpha = pixels[offset + 3] / 255.0;
            double out_alpha = alpha + dest_alpha * (1.0 - alpha);
            if (out_alpha <= 0.0)
            {
                return;
            }
            double back = dest_alpha * (1.0 - alpha);
            pixels[offset] = (byte)((red * alpha + pixels[offset] * back) / out_alpha);
            pixels[offset + 1] = (byte)((green * alpha + pixels[offset + 1] * back) / out_alpha);
            pixels[offset + 2] = (byte)((blue * alpha + pixels[offset + 2] * back) / out_alpha);
            pixels[offset + 3] = (byte)(out_alpha * 255.0);
        }

        /// <summary>
        /// debug 五层叠加——地形网格 · 阻挡格 · 半径 · 高度 · 点击盒（同编辑器 debug 层口径）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="entity_set">实体数据集（类型参数）。</param>
        /// <param name="deco_set">装饰物集合（实例）。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲（只测不写）。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Render_Debug(I_Map map, I_Entity_Set? entity_set, I_Deco_Set? deco_set,
            Render_Frame frame, double cell, double half_x, double half_y, double[] depth, byte[] pixels)
        {
            Draw_Grid_Lines(map, frame, cell, half_x, half_y, depth, pixels);
            Draw_Block_Faces(map, frame, cell, half_x, half_y, depth, pixels);
            if (entity_set != null && deco_set != null)
            {
                Draw_Radius_Discs(entity_set, deco_set, frame, half_x, half_y, depth, pixels);
                Draw_Height_Poles(entity_set, deco_set, frame, half_x, half_y, depth, pixels);
                Draw_Pick_Boxes(entity_set, deco_set, frame, half_x, half_y, depth, pixels);
            }
        }

        /// <summary>
        /// 地形网格线——逻辑格顶点逐段相连（横纵两向 · 顶点高度 + Debug_Lift · 黄）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Draw_Grid_Lines(I_Map map, Render_Frame frame, double cell, double half_x, double half_y,
            double[] depth, byte[] pixels)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            Screen_Point[] previous = new Screen_Point[size_x + 1];
            Screen_Point[] current = new Screen_Point[size_x + 1];
            byte red = ED_Render_Colors.Terrain_Grid.R;
            byte green = ED_Render_Colors.Terrain_Grid.G;
            byte blue = ED_Render_Colors.Terrain_Grid.B;
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    double wx = vx * cell - half_x;
                    double wz = vy * cell - half_y;
                    double wy = (double)map.Get_Vertex_Height(vx, vy) / Fixed_Per_Unit * Height_Visual_Scale + Debug_Lift;
                    current[vx] = Make_Point(frame, wx, wy, wz, 1.0);
                }
                for (int vx = 0; vx < size_x; vx = vx + 1)
                {
                    Draw_Line_Points(frame, depth, pixels, current[vx], current[vx + 1], red, green, blue, 1.0);
                }
                if (vy > 0)
                {
                    for (int vx = 0; vx <= size_x; vx = vx + 1)
                    {
                        Draw_Line_Points(frame, depth, pixels, previous[vx], current[vx], red, green, blue, 1.0);
                    }
                }
                Screen_Point[] swap = previous;
                previous = current;
                current = swap;
            }
        }

        /// <summary>
        /// 阻挡格面——通行等级非自由的子格贴面（整格 16 子格全阻挡合并为一格 · 紫 · 半透明 · 抬 Debug_Lift）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Draw_Block_Faces(I_Map map, Render_Frame frame, double cell, double half_x, double half_y,
            double[] depth, byte[] pixels)
        {
            int sub = I_Map.Sub_Per_Cell;
            int full = sub * sub;
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    int blocked = Count_Blocked_Sub(map, gx, gy);
                    if (blocked == 0)
                    {
                        continue;
                    }
                    if (blocked == full)
                    {
                        Fill_Block_Quad(map, frame, gx, gy, 0, 0, sub, sub, sub, cell, half_x, half_y, depth, pixels);
                        continue;
                    }
                    for (int sy = 0; sy < sub; sy = sy + 1)
                    {
                        for (int sx = 0; sx < sub; sx = sx + 1)
                        {
                            if (map.Get_Pass_Level(gx * sub + sx, gy * sub + sy) == Pass_Level.Pass_Free)
                            {
                                continue;
                            }
                            Fill_Block_Quad(map, frame, gx, gy, sx, sy, sx + 1, sy + 1, sub, cell, half_x, half_y, depth, pixels);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 一个格内通行等级非自由的子格数。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>阻挡子格数。</returns>
        private static int Count_Blocked_Sub(I_Map map, int gx, int gy)
        {
            int sub = I_Map.Sub_Per_Cell;
            int count = 0;
            for (int sy = 0; sy < sub; sy = sy + 1)
            {
                for (int sx = 0; sx < sub; sx = sx + 1)
                {
                    if (map.Get_Pass_Level(gx * sub + sx, gy * sub + sy) != Pass_Level.Pass_Free)
                    {
                        count = count + 1;
                    }
                }
            }
            return count;
        }

        /// <summary>
        /// 填一张阻挡格子格面——四角取格内双线性插值高度，两三角形半透明叠加。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="i0">左角子格步（0..sub）。</param>
        /// <param name="j0">上角子格步（0..sub）。</param>
        /// <param name="i1">右角子格步（0..sub）。</param>
        /// <param name="j1">下角子格步（0..sub）。</param>
        /// <param name="sub">每格子格数。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Fill_Block_Quad(I_Map map, Render_Frame frame, int gx, int gy,
            int i0, int j0, int i1, int j1, int sub, double cell, double half_x, double half_y,
            double[] depth, byte[] pixels)
        {
            Screen_Point p00 = Make_Sub_Point(map, frame, gx, gy, i0, j0, sub, cell, half_x, half_y);
            Screen_Point p10 = Make_Sub_Point(map, frame, gx, gy, i1, j0, sub, cell, half_x, half_y);
            Screen_Point p01 = Make_Sub_Point(map, frame, gx, gy, i0, j1, sub, cell, half_x, half_y);
            Screen_Point p11 = Make_Sub_Point(map, frame, gx, gy, i1, j1, sub, cell, half_x, half_y);
            if (p00.W <= 0.0 || p10.W <= 0.0 || p01.W <= 0.0 || p11.W <= 0.0)
            {
                return;
            }
            byte red = ED_Render_Colors.Block.R;
            byte green = ED_Render_Colors.Block.G;
            byte blue = ED_Render_Colors.Block.B;
            Fill_Triangle(depth, pixels, frame.Width, frame.Height, p00, p10, p11, red, green, blue, false, Layer_Alpha);
            Fill_Triangle(depth, pixels, frame.Width, frame.Height, p00, p11, p01, red, green, blue, false, Layer_Alpha);
        }

        /// <summary>
        /// 造一个子格角点的屏幕顶点——高度取格四顶点双线性插值 + Debug_Lift。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="i">子格角 X 步（0..sub）。</param>
        /// <param name="j">子格角 Y 步（0..sub）。</param>
        /// <param name="sub">每格子格数。</param>
        /// <param name="cell">格距（米）。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <returns>屏幕顶点。</returns>
        private static Screen_Point Make_Sub_Point(I_Map map, Render_Frame frame, int gx, int gy, int i, int j, int sub,
            double cell, double half_x, double half_y)
        {
            double tx = (double)i / (double)sub;
            double ty = (double)j / (double)sub;
            double h00 = map.Get_Vertex_Height(gx, gy);
            double h10 = map.Get_Vertex_Height(gx + 1, gy);
            double h01 = map.Get_Vertex_Height(gx, gy + 1);
            double h11 = map.Get_Vertex_Height(gx + 1, gy + 1);
            double top = h00 + (h10 - h00) * tx;
            double bottom = h01 + (h11 - h01) * tx;
            double height = top + (bottom - top) * ty;
            double wx = ((double)gx + tx) * cell - half_x;
            double wz = ((double)gy + ty) * cell - half_y;
            double wy = height / Fixed_Per_Unit * Height_Visual_Scale + Debug_Lift;
            return Make_Point(frame, wx, wy, wz, 1.0);
        }

        /// <summary>
        /// 半径圆盘层——逐装饰物实例：类型参数 radius × 实例缩放，薄盘（蓝 · 半透明 · 抬 Debug_Lift + Radius_Lift）。
        /// </summary>
        /// <param name="entity_set">实体数据集。</param>
        /// <param name="deco_set">装饰物集合。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Draw_Radius_Discs(I_Entity_Set entity_set, I_Deco_Set deco_set,
            Render_Frame frame, double half_x, double half_y, double[] depth, byte[] pixels)
        {
            byte red = ED_Render_Colors.Radius.R;
            byte green = ED_Render_Colors.Radius.G;
            byte blue = ED_Render_Colors.Radius.B;
            for (int i = 0; i < deco_set.Count; i = i + 1)
            {
                Deco_Instance? maybe = deco_set.Get_Instance(i);
                if (maybe == null)
                {
                    continue;
                }
                Deco_Instance instance = maybe.Value;
                long radius = entity_set.Get_Long(instance.Type_Id, "radius");
                if (radius <= 0)
                {
                    continue;
                }
                double scale = instance.Scale / 1000.0;
                double center_x = instance.X / Fixed_Per_Unit - half_x;
                double center_z = instance.Y / Fixed_Per_Unit - half_y;
                double disc_y = instance.Z / Fixed_Per_Unit * Height_Visual_Scale + Debug_Lift + Radius_Lift;
                double radius_m = radius / Fixed_Per_Unit * scale;
                Screen_Point center = Make_Point(frame, center_x, disc_y, center_z, 1.0);
                if (center.W <= 0.0)
                {
                    continue;
                }
                Screen_Point previous = Make_Point(frame, center_x + radius_m, disc_y, center_z, 1.0);
                for (int s = 1; s <= Pick_Circle_Segments; s = s + 1)
                {
                    double angle = 2.0 * Math.PI * (double)s / (double)Pick_Circle_Segments;
                    Screen_Point current = Make_Point(frame, center_x + Math.Cos(angle) * radius_m, disc_y,
                        center_z + Math.Sin(angle) * radius_m, 1.0);
                    if (previous.W > 0.0 && current.W > 0.0)
                    {
                        Fill_Triangle(depth, pixels, frame.Width, frame.Height, center, previous, current,
                            red, green, blue, false, Layer_Alpha);
                    }
                    previous = current;
                }
            }
        }

        /// <summary>
        /// 高度立柱层——逐装饰物实例：类型参数 height × 实例缩放，自地面（+Debug_Lift）到总高（米黄 · 半透明 · 1 px 线）。
        /// </summary>
        /// <param name="entity_set">实体数据集。</param>
        /// <param name="deco_set">装饰物集合。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Draw_Height_Poles(I_Entity_Set entity_set, I_Deco_Set deco_set,
            Render_Frame frame, double half_x, double half_y, double[] depth, byte[] pixels)
        {
            byte red = ED_Render_Colors.Height.R;
            byte green = ED_Render_Colors.Height.G;
            byte blue = ED_Render_Colors.Height.B;
            for (int i = 0; i < deco_set.Count; i = i + 1)
            {
                Deco_Instance? maybe = deco_set.Get_Instance(i);
                if (maybe == null)
                {
                    continue;
                }
                Deco_Instance instance = maybe.Value;
                long height = entity_set.Get_Long(instance.Type_Id, "height");
                if (height <= 0)
                {
                    continue;
                }
                double scale = instance.Scale / 1000.0;
                double center_x = instance.X / Fixed_Per_Unit - half_x;
                double center_z = instance.Y / Fixed_Per_Unit - half_y;
                double bottom_y = instance.Z / Fixed_Per_Unit * Height_Visual_Scale + Debug_Lift;
                double top_y = bottom_y + height / Fixed_Per_Unit * scale;
                Screen_Point bottom = Make_Point(frame, center_x, bottom_y, center_z, 1.0);
                Screen_Point top = Make_Point(frame, center_x, top_y, center_z, 1.0);
                Draw_Line_Points(frame, depth, pixels, bottom, top, red, green, blue, Layer_Alpha);
            }
        }

        /// <summary>
        /// 点击盒线框层——逐装饰物实例：首取 pick_radius / pick_height（缺参或非正跳过），按 pick_shape 分方柱 / 圆柱。
        /// </summary>
        /// <param name="entity_set">实体数据集。</param>
        /// <param name="deco_set">装饰物集合。</param>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="half_x">横向半宽（米）。</param>
        /// <param name="half_y">纵向半宽（米）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        private static void Draw_Pick_Boxes(I_Entity_Set entity_set, I_Deco_Set deco_set,
            Render_Frame frame, double half_x, double half_y, double[] depth, byte[] pixels)
        {
            for (int i = 0; i < deco_set.Count; i = i + 1)
            {
                Deco_Instance? maybe = deco_set.Get_Instance(i);
                if (maybe == null)
                {
                    continue;
                }
                Deco_Instance instance = maybe.Value;
                long pick_radius = entity_set.Get_Int(instance.Type_Id, "pick_radius");
                long pick_height = entity_set.Get_Int(instance.Type_Id, "pick_height");
                if (pick_radius <= 0 || pick_height <= 0)
                {
                    continue;
                }
                double scale = instance.Scale / 1000.0;
                double center_x = instance.X / Fixed_Per_Unit - half_x;
                double center_z = instance.Y / Fixed_Per_Unit - half_y;
                double ground = instance.Z / Fixed_Per_Unit * Height_Visual_Scale;
                double radius_m = pick_radius / Fixed_Per_Unit * scale;
                double height_m = pick_height / Fixed_Per_Unit * scale;
                bool cylinder = entity_set.Get_Bool(instance.Type_Id, "pick_shape");
                if (cylinder == true)
                {
                    Draw_Pick_Cylinder(frame, depth, pixels, center_x, center_z, ground, radius_m, height_m);
                }
                else
                {
                    Draw_Pick_Box(frame, depth, pixels, center_x, center_z, ground, radius_m, height_m);
                }
            }
        }

        /// <summary>
        /// 点击盒方柱线框——底面 4 边 + 顶面 4 边 + 4 根竖线（共 12 条边 · 红）。
        /// </summary>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="center_x">底面中心世界 X。</param>
        /// <param name="center_z">底面中心世界 Z。</param>
        /// <param name="ground">底面世界高度。</param>
        /// <param name="radius_m">半边长（米）。</param>
        /// <param name="height_m">盒高（米）。</param>
        private static void Draw_Pick_Box(Render_Frame frame, double[] depth, byte[] pixels,
            double center_x, double center_z, double ground, double radius_m, double height_m)
        {
            for (int i = 0; i < 4; i = i + 1)
            {
                int next = (i + 1) % 4;
                double ax = center_x + radius_m * Pick_Box_Corners[i * 2];
                double az = center_z + radius_m * Pick_Box_Corners[i * 2 + 1];
                double bx = center_x + radius_m * Pick_Box_Corners[next * 2];
                double bz = center_z + radius_m * Pick_Box_Corners[next * 2 + 1];
                Draw_Pick_Segment(frame, depth, pixels, ax, ground, az, bx, ground, bz);
                Draw_Pick_Segment(frame, depth, pixels, ax, ground + height_m, az, bx, ground + height_m, bz);
                Draw_Pick_Segment(frame, depth, pixels, ax, ground, az, ax, ground + height_m, az);
            }
        }

        /// <summary>
        /// 点击盒圆柱线框——上下两圆（24 段折线）+ 4 根 45° 起每 90° 的高度线（红）。
        /// </summary>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="center_x">底面圆心世界 X。</param>
        /// <param name="center_z">底面圆心世界 Z。</param>
        /// <param name="ground">底面世界高度。</param>
        /// <param name="radius_m">半径（米）。</param>
        /// <param name="height_m">高（米）。</param>
        private static void Draw_Pick_Cylinder(Render_Frame frame, double[] depth, byte[] pixels,
            double center_x, double center_z, double ground, double radius_m, double height_m)
        {
            for (int i = 0; i < Pick_Circle_Segments; i = i + 1)
            {
                double angle_0 = 2.0 * Math.PI * (double)i / (double)Pick_Circle_Segments;
                double angle_1 = 2.0 * Math.PI * (double)(i + 1) / (double)Pick_Circle_Segments;
                double ax0 = center_x + Math.Cos(angle_0) * radius_m;
                double az0 = center_z + Math.Sin(angle_0) * radius_m;
                double ax1 = center_x + Math.Cos(angle_1) * radius_m;
                double az1 = center_z + Math.Sin(angle_1) * radius_m;
                Draw_Pick_Segment(frame, depth, pixels, ax0, ground, az0, ax1, ground, az1);
                Draw_Pick_Segment(frame, depth, pixels, ax0, ground + height_m, az0, ax1, ground + height_m, az1);
            }
            for (int i = 0; i < 4; i = i + 1)
            {
                double angle = Math.PI * 0.25 + Math.PI * 0.5 * (double)i;
                double px = center_x + Math.Cos(angle) * radius_m;
                double pz = center_z + Math.Sin(angle) * radius_m;
                Draw_Pick_Segment(frame, depth, pixels, px, ground, pz, px, ground + height_m, pz);
            }
        }

        /// <summary>
        /// 画一段点击盒线框（红 · 不透明）。
        /// </summary>
        /// <param name="frame">相机坐标系。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="ax">起点世界 X。</param>
        /// <param name="ay">起点世界高度。</param>
        /// <param name="az">起点世界 Z。</param>
        /// <param name="bx">终点世界 X。</param>
        /// <param name="by">终点世界高度。</param>
        /// <param name="bz">终点世界 Z。</param>
        private static void Draw_Pick_Segment(Render_Frame frame, double[] depth, byte[] pixels,
            double ax, double ay, double az, double bx, double by, double bz)
        {
            Screen_Point a = Make_Point(frame, ax, ay, az, 1.0);
            Screen_Point b = Make_Point(frame, bx, by, bz, 1.0);
            Draw_Line_Points(frame, depth, pixels, a, b,
                ED_Render_Colors.Pick.R, ED_Render_Colors.Pick.G, ED_Render_Colors.Pick.B, 1.0);
        }

        /// <summary>
        /// 画一段屏幕空间线段——按主方向步进，深度插值做测试（不写深度 · 1 px）。
        /// </summary>
        /// <param name="frame">相机坐标系（取宽高）。</param>
        /// <param name="depth">深度缓冲。</param>
        /// <param name="pixels">像素缓冲。</param>
        /// <param name="a">端点 A（W ≤ 0 即无效）。</param>
        /// <param name="b">端点 B（W ≤ 0 即无效）。</param>
        /// <param name="red">颜色红。</param>
        /// <param name="green">颜色绿。</param>
        /// <param name="blue">颜色蓝。</param>
        /// <param name="alpha">透明度。</param>
        private static void Draw_Line_Points(Render_Frame frame, double[] depth, byte[] pixels,
            Screen_Point a, Screen_Point b, double red, double green, double blue, double alpha)
        {
            if (a.W <= 0.0 || b.W <= 0.0)
            {
                return;
            }
            int width = frame.Width;
            int height = frame.Height;
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double steps_double = Math.Max(Math.Abs(dx), Math.Abs(dy));
            int steps = (int)Math.Ceiling(steps_double);
            if (steps < 1)
            {
                steps = 1;
            }
            double step_x = dx / (double)steps;
            double step_y = dy / (double)steps;
            double step_w = (b.W - a.W) / (double)steps;
            double x = a.X;
            double y = a.Y;
            double w = a.W;
            for (int i = 0; i <= steps; i = i + 1)
            {
                int px = (int)Math.Floor(x);
                int py = (int)Math.Floor(y);
                if (px >= 0 && px < width && py >= 0 && py < height)
                {
                    int index = py * width + px;
                    if (w >= depth[index] - w * 0.001)
                    {
                        Composite_Pixel(pixels, index, red, green, blue, alpha);
                    }
                }
                x = x + step_x;
                y = y + step_y;
                w = w + step_w;
            }
        }

        /// <summary>
        /// 相机坐标系——眼位（米）· 右 / 上 / 前单位向量 · 投影缩放 · 输出尺寸。
        /// </summary>
        private struct Render_Frame
        {
            /// <summary>眼位世界 X（米）。</summary>
            public double Eye_X;

            /// <summary>眼位世界高度（米）。</summary>
            public double Eye_Y;

            /// <summary>眼位世界 Z（米）。</summary>
            public double Eye_Z;

            /// <summary>右向量 X。</summary>
            public double Right_X;

            /// <summary>右向量 Y。</summary>
            public double Right_Y;

            /// <summary>右向量 Z。</summary>
            public double Right_Z;

            /// <summary>上向量 X。</summary>
            public double Up_X;

            /// <summary>上向量 Y。</summary>
            public double Up_Y;

            /// <summary>上向量 Z。</summary>
            public double Up_Z;

            /// <summary>前向量 X。</summary>
            public double Forward_X;

            /// <summary>前向量 Y。</summary>
            public double Forward_Y;

            /// <summary>前向量 Z。</summary>
            public double Forward_Z;

            /// <summary>横向投影缩放（1 / (tan 半 FOV × 宽高比)）。</summary>
            public double Scale_X;

            /// <summary>纵向投影缩放（1 / tan 半 FOV）。</summary>
            public double Scale_Y;

            /// <summary>输出宽（像素）。</summary>
            public int Width;

            /// <summary>输出高（像素）。</summary>
            public int Height;
        }

        /// <summary>
        /// 屏幕顶点——投影后的屏幕坐标 · 深度倒数（1/z · 大者近）· 明度系数；W = 0 表示无效（近平面外）。
        /// </summary>
        private struct Screen_Point
        {
            /// <summary>屏幕 X（像素）。</summary>
            public double X;

            /// <summary>屏幕 Y（像素）。</summary>
            public double Y;

            /// <summary>深度倒数 1/z（大者近）；0 = 无效。</summary>
            public double W;

            /// <summary>明度系数（1.0 = 原色）。</summary>
            public double Shade;
        }
    }
}

*/
