using System;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 点击盒拾取——屏幕点到点击盒的纯几何判定。
    /// 只读输入、零状态、零分配：候选盒由调用方持有并复用，本类不缓存、不排序、不改任何东西。
    /// 点选返回单元号（未命中 0）；框选把命中编号写入调用方缓冲并返回写入数。
    /// </summary>
    public static class KGV_Pick_Query
    {
        /// <summary>
        /// 射线判定的方向分量阈值——低于它视为与该轴平行，改走区间包含判定。
        /// </summary>
        private const float Axis_Epsilon = 1e-6f;

        /// <summary>
        /// 点选——屏幕点投出相机射线，取沿射线最近的点击盒。
        /// </summary>
        /// <param name="camera">相机（须属于当前视口）。</param>
        /// <param name="screen">屏幕点（相机所属视口坐标）。</param>
        /// <param name="boxes">候选点击盒。</param>
        /// <returns>命中的单元号；未命中返回 0。</returns>
        public static int Pick_Unit(Camera3D camera, Vector2 screen, ReadOnlySpan<KGV_Pick_Box> boxes)
        {
            if (camera == null || boxes.Length == 0)
            {
                return 0;
            }
            Vector3 origin = camera.ProjectRayOrigin(screen);
            Vector3 direction = camera.ProjectRayNormal(screen);
            int best_id = 0;
            float best_t = float.MaxValue;
            for (int index = 0; index < boxes.Length; index = index + 1)
            {
                float hit_t = 0.0f;
                bool hit = false;
                if (boxes[index].Shape == KGV_Pick_Shape.Cylinder)
                {
                    hit = Hit_Cylinder(origin, direction, boxes[index], out hit_t);
                }
                else
                {
                    hit = Hit_Square(origin, direction, boxes[index], out hit_t);
                }
                if (hit == false)
                {
                    continue;
                }
                if (hit_t < best_t)
                {
                    best_t = hit_t;
                    best_id = boxes[index].Unit_Id;
                    continue;
                }
                if (hit_t == best_t && boxes[index].Unit_Id < best_id)
                {
                    best_id = boxes[index].Unit_Id;
                }
            }
            return best_id;
        }

        /// <summary>框选——底面投影的屏幕包围矩形与屏幕矩形相交的目标全部选中。底面取外接方柱四角（圆柱同取外接方柱，略偏大），四角投影取 min/max；任一角落落在相机后方即跳过该盒。</summary>
        /// <param name="camera">相机（须属于当前视口）。</param>
        /// <param name="screen">屏幕矩形（负宽高自动规整）。</param>
        /// <param name="boxes">候选点击盒。</param>
        /// <param name="unit_ids">输出缓冲；长度即容量上限。</param>
        /// <returns>写入的编号数量；容量不足即停。</returns>
        public static int Box_Select(Camera3D camera, Rect2 screen, ReadOnlySpan<KGV_Pick_Box> boxes, Span<int> unit_ids)
        {
            if (camera == null || boxes.Length == 0 || unit_ids.Length == 0)
            {
                return 0;
            }
            Rect2 selection = screen.Abs();
            int count = 0;
            for (int index = 0; index < boxes.Length; index = index + 1)
            {
                if (count >= unit_ids.Length)
                {
                    break;
                }
                KGV_Pick_Box box = boxes[index];
                float radius = box.Radius;
                float min_x = float.MaxValue;
                float min_y = float.MaxValue;
                float max_x = float.MinValue;
                float max_y = float.MinValue;
                bool usable = true;
                for (int corner_x = 0; corner_x < 2; corner_x = corner_x + 1)
                {
                    float offset_x = -radius;
                    if (corner_x == 1)
                    {
                        offset_x = radius;
                    }
                    for (int corner_z = 0; corner_z < 2; corner_z = corner_z + 1)
                    {
                        float offset_z = -radius;
                        if (corner_z == 1)
                        {
                            offset_z = radius;
                        }
                        Vector3 corner = new Vector3(box.Bottom.X + offset_x, box.Bottom.Y, box.Bottom.Z + offset_z);
                        if (camera.IsPositionBehind(corner) == true)
                        {
                            usable = false;
                            break;
                        }
                        Vector2 projected = camera.UnprojectPosition(corner);
                        if (projected.X < min_x)
                        {
                            min_x = projected.X;
                        }
                        if (projected.X > max_x)
                        {
                            max_x = projected.X;
                        }
                        if (projected.Y < min_y)
                        {
                            min_y = projected.Y;
                        }
                        if (projected.Y > max_y)
                        {
                            max_y = projected.Y;
                        }
                    }
                    if (usable == false)
                    {
                        break;
                    }
                }
                if (usable == false)
                {
                    continue;
                }
                Rect2 bottom_rect = new Rect2(new Vector2(min_x, min_y), new Vector2(max_x - min_x, max_y - min_y));
                if (selection.Intersects(bottom_rect) == false)
                {
                    continue;
                }
                unit_ids[count] = box.Unit_Id;
                count = count + 1;
            }
            return count;
        }

        /// <summary>
        /// 单盒命中——屏幕点是否落在该盒上（debug 外观与单测共用）。
        /// </summary>
        /// <param name="camera">相机。</param>
        /// <param name="screen">屏幕点。</param>
        /// <param name="box">点击盒。</param>
        /// <returns>命中为 true。</returns>
        public static bool Hit_Box(Camera3D camera, Vector2 screen, in KGV_Pick_Box box)
        {
            if (camera == null)
            {
                return false;
            }
            Vector3 origin = camera.ProjectRayOrigin(screen);
            Vector3 direction = camera.ProjectRayNormal(screen);
            float hit_t = 0.0f;
            if (box.Shape == KGV_Pick_Shape.Cylinder)
            {
                return Hit_Cylinder(origin, direction, box, out hit_t);
            }
            return Hit_Square(origin, direction, box, out hit_t);
        }

        /// <summary>
        /// 射线 × 竖直圆柱（轴为 +Y）——先解 Y 区间，再解水平面圆判别式。
        /// </summary>
        /// <param name="origin">射线起点。</param>
        /// <param name="direction">射线方向（已归一化）。</param>
        /// <param name="box">点击盒。</param>
        /// <param name="hit_t">命中处的射线参数。</param>
        /// <returns>命中为 true。</returns>
        private static bool Hit_Cylinder(Vector3 origin, Vector3 direction, in KGV_Pick_Box box, out float hit_t)
        {
            hit_t = 0.0f;
            float radius = box.Radius;
            float axis_lo = box.Bottom.Y;
            float axis_hi = box.Bottom.Y + box.Height;
            float t_lo = float.MinValue;
            float t_hi = float.MaxValue;
            if (Axis_Interval(origin.Y, direction.Y, axis_lo, axis_hi, ref t_lo, ref t_hi) == false)
            {
                return false;
            }
            float offset_x = origin.X - box.Bottom.X;
            float offset_z = origin.Z - box.Bottom.Z;
            float quad_a = direction.X * direction.X + direction.Z * direction.Z;
            float quad_b = 2.0f * (offset_x * direction.X + offset_z * direction.Z);
            float quad_c = offset_x * offset_x + offset_z * offset_z - radius * radius;
            if (quad_a <= Axis_Epsilon)
            {
                if (quad_c > 0.0f)
                {
                    return false;
                }
                float inside_t = Mathf.Max(t_lo, 0.0f);
                if (inside_t > t_hi)
                {
                    return false;
                }
                hit_t = inside_t;
                return true;
            }
            float disc = quad_b * quad_b - 4.0f * quad_a * quad_c;
            if (disc < 0.0f)
            {
                return false;
            }
            float sqrt_disc = Mathf.Sqrt(disc);
            float t_enter = (-quad_b - sqrt_disc) / (2.0f * quad_a);
            float t_exit = (-quad_b + sqrt_disc) / (2.0f * quad_a);
            float enter = Mathf.Max(t_enter, t_lo);
            float exit = Mathf.Min(t_exit, t_hi);
            if (exit < enter || exit < 0.0f)
            {
                return false;
            }
            hit_t = Mathf.Max(enter, 0.0f);
            return true;
        }

        /// <summary>
        /// 射线 × 方形柱——三轴区间（Slab）取交。
        /// </summary>
        /// <param name="origin">射线起点。</param>
        /// <param name="direction">射线方向（已归一化）。</param>
        /// <param name="box">点击盒。</param>
        /// <param name="hit_t">命中处的射线参数。</param>
        /// <returns>命中为 true。</returns>
        private static bool Hit_Square(Vector3 origin, Vector3 direction, in KGV_Pick_Box box, out float hit_t)
        {
            hit_t = 0.0f;
            float half = box.Radius;
            float t_lo = float.MinValue;
            float t_hi = float.MaxValue;
            bool alive = Axis_Interval(origin.X, direction.X, box.Bottom.X - half, box.Bottom.X + half, ref t_lo, ref t_hi);
            if (alive == false)
            {
                return false;
            }
            alive = Axis_Interval(origin.Y, direction.Y, box.Bottom.Y, box.Bottom.Y + box.Height, ref t_lo, ref t_hi);
            if (alive == false)
            {
                return false;
            }
            alive = Axis_Interval(origin.Z, direction.Z, box.Bottom.Z - half, box.Bottom.Z + half, ref t_lo, ref t_hi);
            if (alive == false)
            {
                return false;
            }
            if (t_hi < 0.0f)
            {
                return false;
            }
            hit_t = Mathf.Max(t_lo, 0.0f);
            return true;
        }

        /// <summary>
        /// 单轴区间裁剪——把射线在该轴上的有效参数区间与已有区间取交。
        /// </summary>
        /// <param name="origin">射线上该轴分量。</param>
        /// <param name="direction">方向该轴分量。</param>
        /// <param name="axis_min">盒在该轴的下界。</param>
        /// <param name="axis_max">盒在该轴的上界。</param>
        /// <param name="t_lo">待更新的近界。</param>
        /// <param name="t_hi">待更新的远界。</param>
        /// <returns>区间非空为 true。</returns>
        private static bool Axis_Interval(float origin, float direction, float axis_min, float axis_max, ref float t_lo, ref float t_hi)
        {
            if (Mathf.Abs(direction) <= Axis_Epsilon)
            {
                return origin >= axis_min && origin <= axis_max;
            }
            float t_first = (axis_min - origin) / direction;
            float t_second = (axis_max - origin) / direction;
            float near = Mathf.Min(t_first, t_second);
            float far = Mathf.Max(t_first, t_second);
            if (near > t_lo)
            {
                t_lo = near;
            }
            if (far < t_hi)
            {
                t_hi = far;
            }
            return t_lo <= t_hi;
        }
    }
}
