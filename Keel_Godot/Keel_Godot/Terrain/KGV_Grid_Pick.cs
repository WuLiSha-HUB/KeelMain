using System;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 格点拾取——屏幕点经相机射线与地形高度场求交（K64）：
    /// 粗步进保证不漏地形，八次二分把命中点收敛到亚格精度；读数一律地图视图直读，不做推测。
    /// 高度采样与地形网格 / 贴图面同一口径（格点高度双线性插值 × 可视放大）。
    /// </summary>
    public static class KGV_Grid_Pick
    {
        /// <summary>
        /// 屏幕点拾取——相机射线与地形高度场求交，返回格坐标与地图视图直读的读数。
        /// </summary>
        /// <param name="camera">视口相机。</param>
        /// <param name="map">地图视图。</param>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>拾取读数；未命中返回 <see cref="KGV_Grid_Pick_Result.Miss"/>。</returns>
        public static KGV_Grid_Pick_Result Pick(Camera3D camera, KGV_Map_View map, Vector2 screen_position, float fixed_per_unit, float height_scale)
        {
            Vector3 origin = camera.ProjectRayOrigin(screen_position);
            Vector3 direction = camera.ProjectRayNormal(screen_position);
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float world_x = (float)map.Size_X * cell;
            float world_y = (float)map.Size_Y * cell;
            float longest = world_x;
            if (world_y > longest)
            {
                longest = world_y;
            }
            float max_distance = longest * 4.0f;
            int steps = 512;
            float step = max_distance / (float)steps;
            float previous = 0.0f;
            for (int i = 0; i < steps; i = i + 1)
            {
                float distance = step * (float)i;
                Vector3 point = origin + direction * distance;
                if (point.Y <= Get_Visual_Height(map, point.X, point.Z, fixed_per_unit, height_scale))
                {
                    return Refine_Pick(map, previous, distance, origin, direction, fixed_per_unit, height_scale);
                }
                previous = distance;
            }
            return KGV_Grid_Pick_Result.Miss;
        }

        /// <summary>
        /// 把命中区间二分收紧后组装读数——四项读数一律地图视图直读，不做推测。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="low">已知在地面之上的距离。</param>
        /// <param name="high">已知在地面之下的距离。</param>
        /// <param name="origin">射线起点。</param>
        /// <param name="direction">射线方向（单位向量）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>拾取读数。</returns>
        private static KGV_Grid_Pick_Result Refine_Pick(KGV_Map_View map, float low, float high, Vector3 origin, Vector3 direction, float fixed_per_unit, float height_scale)
        {
            float left = low;
            float right = high;
            for (int i = 0; i < 8; i = i + 1)
            {
                float middle = (left + right) * 0.5f;
                Vector3 point = origin + direction * middle;
                if (point.Y <= Get_Visual_Height(map, point.X, point.Z, fixed_per_unit, height_scale))
                {
                    right = middle;
                    continue;
                }
                left = middle;
            }
            Vector3 hit = origin + direction * right;
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float local_x = (hit.X + half_x) / cell;
            float local_y = (hit.Z + half_y) / cell;
            int gx = Floor_To_Int(local_x);
            int gy = Floor_To_Int(local_y);
            if (gx < 0 || gy < 0 || gx >= map.Size_X || gy >= map.Size_Y)
            {
                return KGV_Grid_Pick_Result.Miss;
            }
            int sx = Floor_To_Int(local_x * KGV_Map_View.Sub_Per_Cell);
            int sy = Floor_To_Int(local_y * KGV_Map_View.Sub_Per_Cell);
            return new KGV_Grid_Pick_Result(gx, gy, sx, sy, map.Get_Terrain(gx, gy), map.Get_Pass_Level(sx, sy), map.Get_Vertex_Height(gx, gy), hit);
        }

        /// <summary>
        /// 世界坐标处的地面可视高度——格点高度双线性插值后乘可视放大系数（与地形网格同一口径）。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="world_position_x">世界 X（引擎单位）。</param>
        /// <param name="world_position_z">世界 Z（引擎单位）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>地面高度（引擎单位）。</returns>
        public static float Get_Visual_Height(KGV_Map_View map, float world_position_x, float world_position_z, float fixed_per_unit, float height_scale)
        {
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float fx = (world_position_x + half_x) / cell;
            float fy = (world_position_z + half_y) / cell;
            int x0 = Floor_To_Int(fx);
            int y0 = Floor_To_Int(fy);
            float tx = fx - (float)x0;
            float ty = fy - (float)y0;
            int sample_x0 = Clamp_Vertex(x0, map.Size_X);
            int sample_y0 = Clamp_Vertex(y0, map.Size_Y);
            int sample_x1 = Clamp_Vertex(x0 + 1, map.Size_X);
            int sample_y1 = Clamp_Vertex(y0 + 1, map.Size_Y);
            float h00 = (float)map.Get_Vertex_Height(sample_x0, sample_y0);
            float h10 = (float)map.Get_Vertex_Height(sample_x1, sample_y0);
            float h01 = (float)map.Get_Vertex_Height(sample_x0, sample_y1);
            float h11 = (float)map.Get_Vertex_Height(sample_x1, sample_y1);
            float top = h00 + (h10 - h00) * tx;
            float bottom = h01 + (h11 - h01) * tx;
            float height = top + (bottom - top) * ty;
            return height / fixed_per_unit * height_scale;
        }

        /// <summary>
        /// 格中心的世界坐标——拾取往返断言与后续拾取联动共用。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>世界坐标（引擎单位，Y 取该格点可视高度）。</returns>
        public static Vector3 Get_World_Of_Cell(KGV_Map_View map, int grid_x, int grid_y, float fixed_per_unit, float height_scale)
        {
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float world_x = ((float)grid_x + 0.5f) * cell - half_x;
            float world_z = ((float)grid_y + 0.5f) * cell - half_y;
            float world_y = Get_Visual_Height(map, world_x, world_z, fixed_per_unit, height_scale);
            return new Vector3(world_x, world_y, world_z);
        }

        /// <summary>
        /// 向下取整——负坐标也按数轴方向取整（拾取落在地图外时坐标可为负）。
        /// </summary>
        /// <param name="value">数值。</param>
        /// <returns>取整结果。</returns>
        private static int Floor_To_Int(float value)
        {
            return (int)Math.Floor(value);
        }

        /// <summary>
        /// 顶点下标钳制——采样越界时贴边取值，避免把地图外当成平地。
        /// </summary>
        /// <param name="value">下标。</param>
        /// <param name="max">上界（含）。</param>
        /// <returns>钳制后的下标。</returns>
        private static int Clamp_Vertex(int value, int max)
        {
            if (value < 0)
            {
                return 0;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }
    }
}
