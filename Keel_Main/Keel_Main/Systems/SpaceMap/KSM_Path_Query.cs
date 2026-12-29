using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Keel_Main
{
    /// <summary>
    /// 静态网格寻路查询——三半径档 · HPA 两层（门户抽象 + 簇内细化）· 加权 A* · 航点输出。
    /// 纯只读查询：不写任何状态、不进 Tick、无数据块；预计算图懒建（首次用到该档才建）。
    /// 搜索与输出分离——搜索走节点网格，输出是拉直后的航点（相邻航点间直线可走 · 含余量）。
    /// </summary>
    public sealed class KSM_Path_Query
    {
        /// <summary>
        /// 簇边长（节点）——HPA 分簇用的边长。
        /// </summary>
        private const int Cluster_Size = 16;

        /// <summary>
        /// 拉直余量·近距（千分位定点 · 0.25 米 = 25 世界单位）。
        /// </summary>
        private const long Margin_Near = 25000;

        /// <summary>
        /// 拉直余量·远距分界（格数）——段长跨过该值改 1 格余量。
        /// </summary>
        private const int Far_Span_Cells = 8;

        /// <summary>
        /// clearance 距离场单位换算——1/10 子格 → 千分位定点。
        /// </summary>
        private const long Clear_Unit = 2500;

        /// <summary>
        /// clearance 快判保守余量——点偏移 + 阻挡子格半对角（≈ 2 × 17678 千分位）。
        /// </summary>
        private const long Clear_Slack = 35356;

        /// <summary>
        /// 小档半径上界（千分位定点 · 0.5 米）。
        /// </summary>
        private const long Radius_S = 50000;

        /// <summary>
        /// 中档半径上界（千分位定点 · 1.0 米）。
        /// </summary>
        private const long Radius_M = 100000;

        /// <summary>
        /// 大档半径上界（千分位定点 · 2.0 米）。
        /// </summary>
        private const long Radius_L = 200000;

        /// <summary>
        /// 直步代价（千分位 · 1 格 = 1000）。
        /// </summary>
        private const int Step_Cost = 1000;

        /// <summary>
        /// 斜步代价（千分位 · √2 × 1000 ≈ 1414）。
        /// </summary>
        private const int Diag_Cost = 1414;

        /// <summary>
        /// 加权 A* 的加权系数（w = 2：弃最优换搜索量）。
        /// </summary>
        private const int Weight = 2;

        /// <summary>
        /// 无穷大代价（防溢出留量）。
        /// </summary>
        private const int Inf = 1073741824;

        /// <summary>
        /// 终点吸附搜索的最大半径（节点数）。
        /// </summary>
        private const int Nearest_Limit = 16;

        /// <summary>
        /// 八邻接 X 偏移（固定顺序 · 确定性）。
        /// </summary>
        private static readonly int[] Dir_DX = new int[8] { 1, -1, 0, 0, 1, 1, -1, -1 };

        /// <summary>
        /// 八邻接 Y 偏移（固定顺序 · 确定性）。
        /// </summary>
        private static readonly int[] Dir_DY = new int[8] { 0, 0, 1, -1, 1, -1, 1, -1 };

        /// <summary>
        /// 八邻接步代价（前 4 项直、后 4 项斜）。
        /// </summary>
        private static readonly int[] Dir_Cost = new int[8] { Step_Cost, Step_Cost, Step_Cost, Step_Cost, Diag_Cost, Diag_Cost, Diag_Cost, Diag_Cost };

        /// <summary>
        /// 地图数据集——查询的只读来源。
        /// </summary>
        private readonly KSM_Map_Data _map;

        /// <summary>
        /// 六张图缓存——下标 = 通行能力（0 walk / 1 fly）× 3 + 档位（0 S / 1 M / 2 L）。
        /// </summary>
        private readonly Sheet?[] _sheets;
        /// <summary>
        /// 分段计时读数——最近一次建图与最近一次查询（诊断量 · 不进块 · 不进快照）。
        /// </summary>
        private KSM_Path_Timing _timing;
        /// <summary>
        /// clearance 距离场缓存——下标 = 通行能力（0 walk / 1 fly）；首次建图时惰性建（派生量）。
        /// </summary>
        private readonly KSM_Clearance_Field?[] _clearances = new KSM_Clearance_Field?[2];

        /// <summary>
        /// 建一个寻路查询（绑地图数据集；不预建任何图 · 首次寻路才建）。
        /// </summary>
        /// <param name="map">地图数据集（非空）。</param>
        public KSM_Path_Query(KSM_Map_Data map)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            _map = map;
            _sheets = new Sheet?[6];
        }

        /// <summary>
        /// 寻路——半径决定档位（0.5 / 1.0 / 2.0 米上界），输出航点写入缓冲区（不含起点 · 末点 = 终点）。
        /// Path_OK 完整抵达；Path_Partial 部分路径（预算截断 / 3 点上限）；其余为具名失败。
        /// </summary>
        /// <param name="from">起点（世界坐标 · 千分位定点）。</param>
        /// <param name="to">终点（世界坐标 · 千分位定点）。</param>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <param name="allowed">通行能力（Pass_Free = walk · Block_Walk = fly）。</param>
        /// <param name="budget">搜索预算（扩展节点上限 · 正整数）。</param>
        /// <param name="buffer">航点缓冲区（调用方持有 · 结果写入 · 入口先清空）。</param>
        /// <returns>寻路结果。</returns>
        public KSM_Path_Result Find_Path(
            KSM_Point from,
            KSM_Point to,
            long radius,
            Pass_Level allowed,
            int budget,
            KSM_Path_Buffer buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException("buffer", "航点缓冲区不可为 null");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            if (budget <= 0)
            {
                throw new ArgumentOutOfRangeException("budget", "预算须为正整数");
            }
            int allowed_index;
            if (allowed == Pass_Level.Pass_Free)
            {
                allowed_index = 0;
            }
            else if (allowed == Pass_Level.Block_Walk)
            {
                allowed_index = 1;
            }
            else
            {
                throw new ArgumentException("通行能力只接受 Pass_Free / Block_Walk ｜ allowed=" + allowed.ToString(), "allowed");
            }
            buffer.Clear();
            _timing.Query_Local_Start_Us = 0;
            _timing.Query_Local_Goal_Us = 0;
            _timing.Query_Abstract_Us = 0;
            _timing.Query_Reconstruct_Us = 0;
            _timing.Query_Output_Us = 0;
            _timing.Query_Expand_Count = 0;
            int tier;
            if (radius <= Radius_S)
            {
                tier = 0;
            }
            else if (radius <= Radius_M)
            {
                tier = 1;
            }
            else if (radius <= Radius_L)
            {
                tier = 2;
            }
            else
            {
                return KSM_Path_Result.Path_Fail_Radius;
            }
            int slot = allowed_index * 3 + tier;
            Sheet? cached = _sheets[slot];
            if (cached == null)
            {
                cached = Build_Sheet(tier, allowed);
                _sheets[slot] = cached;
            }
            long t_query = Stopwatch.GetTimestamp();
            KSM_Path_Result result = Run_Query(cached, from, to, radius, budget, buffer);
            _timing.Query_Total_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_query);
            return result;
        }
        /// <summary>
        /// 取最近一次分段计时读数——建图三段 + 查询五段 + 合计与扩展节点数（诊断量 · 不进块 · 不进快照）。
        /// </summary>
        /// <returns>计时读数副本。</returns>
        public KSM_Path_Timing Get_Timing()
        {
            return _timing;
        }
        /// <summary>
        /// 时间戳差换算为微秒——Stopwatch 时间戳按频率折算。
        /// </summary>
        /// <param name="ticks">时间戳差。</param>
        /// <returns>微秒数。</returns>
        private static long Ticks_To_Us(long ticks)
        {
            return ticks * 1000000 / Stopwatch.Frequency;
        }
        /// <summary>
        /// 建 clearance 距离场——子格级：阻挡子格置 0，其余两遍 chamfer（正交 10 / 斜 14 个 1/10 子格单位）。
        /// </summary>
        /// <param name="allowed">通行能力（可通行最高子格等级）。</param>
        /// <returns>距离场。</returns>
        private KSM_Clearance_Field Build_Clearance(Pass_Level allowed)
        {
            long cell = _map.Cell_Size;
            int sub = (int)(cell / I_Map.Sub_Per_Cell);
            int sx_max = _map.Size_X * I_Map.Sub_Per_Cell;
            int sy_max = _map.Size_Y * I_Map.Sub_Per_Cell;
            ushort[] dist = new ushort[sx_max * sy_max];
            for (int sy = 0; sy < sy_max; sy = sy + 1)
            {
                for (int sx = 0; sx < sx_max; sx = sx + 1)
                {
                    if ((int)_map.Get_Pass_Level(sx, sy) > (int)allowed)
                    {
                        dist[sy * sx_max + sx] = 0;
                    }
                    else
                    {
                        dist[sy * sx_max + sx] = ushort.MaxValue;
                    }
                }
            }
            for (int y = 0; y < sy_max; y = y + 1)
            {
                for (int x = 0; x < sx_max; x = x + 1)
                {
                    int idx = y * sx_max + x;
                    if (dist[idx] == 0)
                    {
                        continue;
                    }
                    int best = dist[idx];
                    if (x > 0)
                    {
                        int c = dist[idx - 1] + 10;
                        if (c < best)
                        {
                            best = c;
                        }
                    }
                    if (y > 0)
                    {
                        int c = dist[idx - sx_max] + 10;
                        if (c < best)
                        {
                            best = c;
                        }
                        if (x > 0)
                        {
                            c = dist[idx - sx_max - 1] + 14;
                            if (c < best)
                            {
                                best = c;
                            }
                        }
                        if (x + 1 < sx_max)
                        {
                            c = dist[idx - sx_max + 1] + 14;
                            if (c < best)
                            {
                                best = c;
                            }
                        }
                    }
                    if (best > ushort.MaxValue)
                    {
                        best = ushort.MaxValue;
                    }
                    dist[idx] = (ushort)best;
                }
            }
            for (int y = sy_max - 1; y >= 0; y = y - 1)
            {
                for (int x = sx_max - 1; x >= 0; x = x - 1)
                {
                    int idx = y * sx_max + x;
                    if (dist[idx] == 0)
                    {
                        continue;
                    }
                    int best = dist[idx];
                    if (x + 1 < sx_max)
                    {
                        int c = dist[idx + 1] + 10;
                        if (c < best)
                        {
                            best = c;
                        }
                    }
                    if (y + 1 < sy_max)
                    {
                        int c = dist[idx + sx_max] + 10;
                        if (c < best)
                        {
                            best = c;
                        }
                        if (x + 1 < sx_max)
                        {
                            c = dist[idx + sx_max + 1] + 14;
                            if (c < best)
                            {
                                best = c;
                            }
                        }
                        if (x > 0)
                        {
                            c = dist[idx + sx_max - 1] + 14;
                            if (c < best)
                            {
                                best = c;
                            }
                        }
                    }
                    if (best > ushort.MaxValue)
                    {
                        best = ushort.MaxValue;
                    }
                    dist[idx] = (ushort)best;
                }
            }
            KSM_Clearance_Field field = new KSM_Clearance_Field();
            field.Sub_Size = sub;
            field.Sub_X = sx_max;
            field.Sub_Y = sy_max;
            field.Extent_X = _map.World_Extent_X;
            field.Extent_Y = _map.World_Extent_Y;
            field.Dist = dist;
            return field;
        }
        /// <summary>
        /// 取 clearance 距离场——按通行能力惰性建（首次用到处建一次）。
        /// </summary>
        /// <param name="allowed">通行能力。</param>
        /// <returns>距离场。</returns>
        private KSM_Clearance_Field Get_Clearance(Pass_Level allowed)
        {
            int index = 0;
            if (allowed == Pass_Level.Block_Walk)
            {
                index = 1;
            }
            KSM_Clearance_Field? field = _clearances[index];
            if (field == null)
            {
                field = Build_Clearance(allowed);
                _clearances[index] = field;
            }
            return field;
        }
        /// <summary>
        /// 点可站快判——clearance 距离场 O(1) 快过；落在保守阈值带内回落精确 Can_Stand。
        /// </summary>
        /// <param name="s">图（取 clearance 场与通行能力）。</param>
        /// <param name="x">点 X（千分位定点）。</param>
        /// <param name="y">点 Y（千分位定点）。</param>
        /// <param name="radius">圆半径（千分位定点 · 含余量）。</param>
        /// <param name="core_radius">本体半径（千分位定点）——边界判据只认本体半径（越界判本体不判余量）。</param>
        /// <returns>圆内无阻挡返回 true。</returns>
        private bool Point_Clear(Sheet s, long x, long y, long radius, long core_radius)
        {
            KSM_Clearance_Field? field = s.Clearance;
            if (field == null)
            {
                return KSM_Grid_Query.Can_Stand(_map, new KSM_Point(x, y, 0), radius, s.Allowed);
            }
            if (x - core_radius < 0 || y - core_radius < 0)
            {
                return false;
            }
            if (x + core_radius > field.Extent_X || y + core_radius > field.Extent_Y)
            {
                return false;
            }
            int sx = (int)(x / field.Sub_Size);
            int sy = (int)(y / field.Sub_Size);
            if (sx >= field.Sub_X)
            {
                sx = field.Sub_X - 1;
            }
            if (sy >= field.Sub_Y)
            {
                sy = field.Sub_Y - 1;
            }
            long dist = (long)field.Dist[sy * field.Sub_X + sx] * Clear_Unit;
            if (dist * 97 / 100 > radius + Clear_Slack)
            {
                return true;
            }
            return KSM_Grid_Query.Can_Stand(_map, new KSM_Point(x, y, 0), radius, s.Allowed);
        }
        /// <summary>
        /// 整数平方根（向下取整）——牛顿迭代。
        /// </summary>
        /// <param name="value">非负数。</param>
        /// <returns>floor(sqrt(value))。</returns>
        private static long Isqrt(long value)
        {
            if (value <= 0)
            {
                return 0;
            }
            long x = value;
            long y = (x + 1) / 2;
            while (y < x)
            {
                x = y;
                y = (x + value / x) / 2;
            }
            return x;
        }
        /// <summary>
        /// 采样步长覆盖界——h = 2·√(R² − r²)：该步长下采样圆的并集覆盖半径 r 的扫掠胶囊。
        /// </summary>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <param name="check_radius">采样圆半径（单位半径 + 余量）。</param>
        /// <returns>步长（千分位定点 · 至少 1）。</returns>
        private static long Coverage_Step(long radius, long check_radius)
        {
            long sq = (long)((Int128)(check_radius - radius) * (check_radius + radius));
            long step = 2 * Isqrt(sq);
            if (step < 1)
            {
                step = 1;
            }
            return step;
        }
        /// <summary>
        /// 开放簇解析距离——全可走簇内各节点距离 = 起点的 octile 距离（免 Dijkstra）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="cx">簇 X 下标。</param>
        /// <param name="cy">簇 Y 下标。</param>
        /// <param name="start_cell">起点节点。</param>
        /// <param name="dist">输出——簇内距离数组（长度 ≥ 簇内格数）。</param>
        private static void Fill_Open_Distances(Sheet s, int cx, int cy, int start_cell, int[] dist)
        {
            int x0 = cx * Cluster_Size;
            int y0 = cy * Cluster_Size;
            int w = Math.Min(Cluster_Size, s.W - x0);
            int h = Math.Min(Cluster_Size, s.H - y0);
            int sx = start_cell % s.W - x0;
            int sy = start_cell / s.W - y0;
            for (int ly = 0; ly < h; ly = ly + 1)
            {
                for (int lx = 0; lx < w; lx = lx + 1)
                {
                    int dx = lx - sx;
                    int dy = ly - sy;
                    if (dx < 0)
                    {
                        dx = -dx;
                    }
                    if (dy < 0)
                    {
                        dy = -dy;
                    }
                    int mn = dx < dy ? dx : dy;
                    int mx = dx > dy ? dx : dy;
                    dist[ly * w + lx] = mn * Diag_Cost + (mx - mn) * Step_Cost;
                }
            }
        }
        /// <summary>
        /// 直线节点序列追加——簇内全可走时直接铺出从起点到终点的节点串（不含起点 · 含终点）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="nodes">节点序列（就地追加）。</param>
        /// <param name="from_cell">段起点节点（已在序列中 · 不重复追加）。</param>
        /// <param name="to_cell">段终点节点（追加至该点）。</param>
        private static void Append_Line(Sheet s, List<int> nodes, int from_cell, int to_cell)
        {
            int x = from_cell % s.W;
            int y = from_cell / s.W;
            int tx = to_cell % s.W;
            int ty = to_cell / s.W;
            while (x != tx || y != ty)
            {
                if (x < tx)
                {
                    x = x + 1;
                }
                else if (x > tx)
                {
                    x = x - 1;
                }
                if (y < ty)
                {
                    y = y + 1;
                }
                else if (y > ty)
                {
                    y = y - 1;
                }
                nodes.Add(y * s.W + x);
            }
        }

        /// <summary>
        /// 主查询——起终点定位 → 同簇直通 / 抽象 A* → 细化 → 拉直 → 写航点。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="from">起点。</param>
        /// <param name="to">终点。</param>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <param name="budget">搜索预算。</param>
        /// <param name="buffer">航点缓冲区。</param>
        /// <returns>寻路结果。</returns>
        private KSM_Path_Result Run_Query(
            Sheet s,
            KSM_Point from,
            KSM_Point to,
            long radius,
            int budget,
            KSM_Path_Buffer buffer)
        {
            if (from.X < 0 || from.Y < 0)
            {
                return KSM_Path_Result.Path_Fail_Start;
            }
            int sx = (int)(from.X / s.Side);
            int sy = (int)(from.Y / s.Side);
            if (sx >= s.W || sy >= s.H)
            {
                return KSM_Path_Result.Path_Fail_Start;
            }
            int sn = sy * s.W + sx;
            if (s.Walkable[sn] == 0)
            {
                return KSM_Path_Result.Path_Fail_Start;
            }
            int gx = (int)(to.X / s.Side);
            int gy = (int)(to.Y / s.Side);
            int gn;
            bool absorbed = false;
            if (to.X >= 0 && to.Y >= 0 && gx < s.W && gy < s.H && s.Walkable[gy * s.W + gx] == 1)
            {
                gn = gy * s.W + gx;
            }
            else
            {
                gn = Find_Nearest_Walkable(s, gx, gy);
                absorbed = true;
                if (gn < 0)
                {
                    return KSM_Path_Result.Path_Fail_Goal;
                }
            }
            int gnx = gn % s.W;
            int gny = gn / s.W;
            KSM_Point goal_point = absorbed == true ? Node_Center(s, gn) : to;
            if (sn == gn)
            {
                buffer.Add(goal_point);
                return KSM_Path_Result.Path_OK;
            }
            // [0] L0 直给——起终点直线可见即直接出单航点（不进搜索）
            if (Segment_Clear(s, from, goal_point, radius) == true)
            {
                buffer.Add(goal_point);
                return KSM_Path_Result.Path_OK;
            }
            int scx = sx / Cluster_Size;
            int scy = sy / Cluster_Size;
            int gcx = gnx / Cluster_Size;
            int gcy = gny / Cluster_Size;
            int scluster = scy * s.Cluster_W + scx;

            // [1] 起点簇内 Dijkstra
            long t_local_start = Stopwatch.GetTimestamp();
            if (s.Cluster_Open[scluster] == true)
            {
                Fill_Open_Distances(s, scx, scy, sn, s.Dist_A);
            }
            else
            {
                Local_Dijkstra(s, scx, scy, sn, s.Dist_A, s.Parent_A);
            }
            _timing.Query_Local_Start_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_local_start);

            // [2] 同簇直通——簇内可达即直接出路径
            if (scx == gcx && scy == gcy)
            {
                if (s.Cluster_Open[scluster] == true)
                {
                    long t_open = Stopwatch.GetTimestamp();
                    List<int> open_nodes = new List<int>();
                    open_nodes.Add(sn);
                    Append_Line(s, open_nodes, sn, gn);
                    _timing.Query_Reconstruct_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_open);
                    long t_open_out = Stopwatch.GetTimestamp();
                    KSM_Path_Result open_result = Output_Waypoints(s, open_nodes, from, goal_point, radius, true, buffer, false);
                    _timing.Query_Output_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_open_out);
                    return open_result;
                }
                if (s.Dist_A[Local_Index(s, scx, scy, gn)] < Inf)
                {
                    long t_direct = Stopwatch.GetTimestamp();
                    List<int> direct = Trace_Parent(s, scx, scy, gn, s.Parent_A);
                    _timing.Query_Reconstruct_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_direct);
                    long t_direct_out = Stopwatch.GetTimestamp();
                    KSM_Path_Result direct_result = Output_Waypoints(s, direct, from, goal_point, radius, true, buffer, false);
                    _timing.Query_Output_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_direct_out);
                    return direct_result;
                }
            }

            // [3] 终点簇内 Dijkstra
            long t_local_goal = Stopwatch.GetTimestamp();
            if (s.Cluster_Open[gcy * s.Cluster_W + gcx] == true)
            {
                Fill_Open_Distances(s, gcx, gcy, gn, s.Dist_G);
            }
            else
            {
                Local_Dijkstra(s, gcx, gcy, gn, s.Dist_G, null);
            }
            _timing.Query_Local_Goal_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_local_goal);

            // [4] 抽象图 A*——种子 = 起点簇端点 · 目标访问 = 终点簇端点
            long t_abstract = Stopwatch.GetTimestamp();
            int stamp = s.Query_Stamp + 1;
            s.Query_Stamp = stamp;
            for (int i = 0; i < s.Endpoint_Count; i = i + 1)
            {
                s.Abs_G[i] = Inf;
                s.Abs_F[i] = Inf;
            }
            s.Heap.Clear();
            int ep_start = s.Cluster_Ep_Start[scluster];
            int ep_end = s.Cluster_Ep_Start[scluster + 1];
            for (int i = ep_start; i < ep_end; i = i + 1)
            {
                int e = s.Cluster_Ep_Items[i];
                int li = Local_Index(s, scx, scy, s.Endpoint_Cell[e]);
                int d = s.Dist_A[li];
                if (d >= Inf)
                {
                    continue;
                }
                s.Abs_G[e] = d;
                s.Abs_Parent[e] = -1;
                int f = d + Weight * Heuristic(s, e, gnx, gny);
                s.Abs_F[e] = f;
                s.Heap.Push(f, e);
            }
            int gcluster = gcy * s.Cluster_W + gcx;
            int gp_start = s.Cluster_Ep_Start[gcluster];
            int gp_end = s.Cluster_Ep_Start[gcluster + 1];
            for (int i = gp_start; i < gp_end; i = i + 1)
            {
                int e = s.Cluster_Ep_Items[i];
                int li = Local_Index(s, gcx, gcy, s.Endpoint_Cell[e]);
                int d = s.Dist_G[li];
                if (d < Inf)
                {
                    s.Goal_Cost[e] = d;
                    s.Goal_Stamp[e] = stamp;
                }
            }
            int expansions = 0;
            bool budget_hit = false;
            int best_endpoint = -1;
            int best_total = Inf;
            int best_h_node = -1;
            int best_h = int.MaxValue;
            while (s.Heap.Count > 0)
            {
                int f = 0;
                int e = s.Heap.Pop(out f);
                if (s.Abs_Closed[e] == stamp)
                {
                    continue;
                }
                if (f != s.Abs_F[e])
                {
                    continue;
                }
                s.Abs_Closed[e] = stamp;
                expansions = expansions + 1;
                if (expansions > budget)
                {
                    budget_hit = true;
                    break;
                }
                if (s.Goal_Stamp[e] == stamp)
                {
                    int total = s.Abs_G[e] + s.Goal_Cost[e];
                    if (total < best_total)
                    {
                        best_total = total;
                        best_endpoint = e;
                    }
                }
                int he = Heuristic(s, e, gnx, gny);
                if (he < best_h)
                {
                    best_h = he;
                    best_h_node = e;
                }
                if (best_endpoint >= 0 && s.Heap.Count > 0 && s.Heap.Peek_Key() >= best_total)
                {
                    break;
                }
                for (int k = s.Adj_Head[e]; k >= 0; k = s.Adj_Next[k])
                {
                    int target = s.Adj_To[k];
                    if (s.Abs_Closed[target] == stamp)
                    {
                        continue;
                    }
                    int ng = s.Abs_G[e] + s.Adj_Cost[k];
                    if (ng < s.Abs_G[target])
                    {
                        s.Abs_G[target] = ng;
                        s.Abs_Parent[target] = e;
                        int ft = ng + Weight * Heuristic(s, target, gnx, gny);
                        s.Abs_F[target] = ft;
                        s.Heap.Push(ft, target);
                    }
                }
            }
            _timing.Query_Abstract_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_abstract);
            _timing.Query_Expand_Count = expansions;

            // [5] 结果分派——完整 / 部分 / 失败
            if (best_endpoint >= 0)
            {
                List<int> nodes = new List<int>();
                long t_reconstruct = Stopwatch.GetTimestamp();
                bool reconstructed = Reconstruct(s, nodes, best_endpoint, sn, gn, scx, scy, gcx, gcy, true);
                _timing.Query_Reconstruct_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_reconstruct);
                if (reconstructed == false)
                {
                    return KSM_Path_Result.Path_Fail_Unreachable;
                }
                long t_output = Stopwatch.GetTimestamp();
                KSM_Path_Result output_result = Output_Waypoints(s, nodes, from, goal_point, radius, true, buffer, false);
                _timing.Query_Output_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_output);
                return output_result;
            }
            if (budget_hit == true && best_h_node >= 0)
            {
                List<int> nodes = new List<int>();
                long t_reconstruct = Stopwatch.GetTimestamp();
                Reconstruct(s, nodes, best_h_node, sn, gn, scx, scy, gcx, gcy, false);
                _timing.Query_Reconstruct_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_reconstruct);
                long t_output = Stopwatch.GetTimestamp();
                KSM_Path_Result output_result = Output_Waypoints(s, nodes, from, goal_point, radius, false, buffer, true);
                _timing.Query_Output_Us = Ticks_To_Us(Stopwatch.GetTimestamp() - t_output);
                return output_result;
            }
            if (budget_hit == true)
            {
                return KSM_Path_Result.Path_Fail_Budget;
            }
            return KSM_Path_Result.Path_Fail_Unreachable;
        }

        /// <summary>
        /// 端点链重建——沿抽象父链回溯起点→终点，逐段细化出节点序列（跨簇 1 步 · 同簇簇内 Dijkstra 路径）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="nodes">输出——节点序列（含起点节点 · 末元素为目标节点）。</param>
        /// <param name="endpoint">末端端点。</param>
        /// <param name="sn">起点节点。</param>
        /// <param name="gn">终点节点。</param>
        /// <param name="scx">起点簇 X 下标。</param>
        /// <param name="scy">起点簇 Y 下标。</param>
        /// <param name="gcx">终点簇 X 下标。</param>
        /// <param name="gcy">终点簇 Y 下标。</param>
        /// <param name="to_goal">true = 接终点（完整路径）· false = 停在末端端点（部分路径）。</param>
        /// <returns>重建成功返回 true。</returns>
        private bool Reconstruct(
            Sheet s,
            List<int> nodes,
            int endpoint,
            int sn,
            int gn,
            int scx,
            int scy,
            int gcx,
            int gcy,
            bool to_goal)
        {
            List<int> chain = new List<int>();
            int e = endpoint;
            while (e >= 0)
            {
                chain.Add(e);
                e = s.Abs_Parent[e];
            }
            chain.Reverse();
            nodes.Add(sn);
            if (Append_Segment(s, nodes, scx, scy, sn, s.Endpoint_Cell[chain[0]]) == false)
            {
                return false;
            }
            for (int i = 1; i < chain.Count; i = i + 1)
            {
                int prev = chain[i - 1];
                int cur = chain[i];
                if (s.Endpoint_Cluster[prev] != s.Endpoint_Cluster[cur])
                {
                    nodes.Add(s.Endpoint_Cell[cur]);
                    continue;
                }
                int cluster = s.Endpoint_Cluster[cur];
                int cx = cluster % s.Cluster_W;
                int cy = cluster / s.Cluster_W;
                if (Append_Segment(s, nodes, cx, cy, s.Endpoint_Cell[prev], s.Endpoint_Cell[cur]) == false)
                {
                    return false;
                }
            }
            if (to_goal == true)
            {
                int last = chain[chain.Count - 1];
                if (Append_Segment(s, nodes, gcx, gcy, s.Endpoint_Cell[last], gn) == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 簇内段追加——簇内 Dijkstra 求 from→to 的路径并追加到节点序列（跳过首元素 · 已在序列中）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="nodes">节点序列（就地追加）。</param>
        /// <param name="cx">簇 X 下标。</param>
        /// <param name="cy">簇 Y 下标。</param>
        /// <param name="from_cell">段起点节点。</param>
        /// <param name="to_cell">段终点节点。</param>
        /// <returns>可达返回 true。</returns>
        private bool Append_Segment(Sheet s, List<int> nodes, int cx, int cy, int from_cell, int to_cell)
        {
            if (from_cell == to_cell)
            {
                return true;
            }
            if (s.Cluster_Open[cy * s.Cluster_W + cx] == true)
            {
                Append_Line(s, nodes, from_cell, to_cell);
                return true;
            }
            Local_Dijkstra(s, cx, cy, from_cell, s.Dist_A, s.Parent_A);
            int li = Local_Index(s, cx, cy, to_cell);
            if (s.Dist_A[li] >= Inf)
            {
                return false;
            }
            List<int> seg = Trace_Parent(s, cx, cy, to_cell, s.Parent_A);
            for (int i = 1; i < seg.Count; i = i + 1)
            {
                nodes.Add(seg[i]);
            }
            return true;
        }

        /// <summary>
        /// 沿前驱数组回溯出节点序列（起点在前 · 目标在后）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="cx">簇 X 下标。</param>
        /// <param name="cy">簇 Y 下标。</param>
        /// <param name="target_cell">目标节点。</param>
        /// <param name="parent">前驱数组（簇内局部下标）。</param>
        /// <returns>节点序列。</returns>
        private static List<int> Trace_Parent(Sheet s, int cx, int cy, int target_cell, int[] parent)
        {
            int x0 = cx * Cluster_Size;
            int y0 = cy * Cluster_Size;
            int w = Math.Min(Cluster_Size, s.W - x0);
            int lx = target_cell % s.W - x0;
            int ly = target_cell / s.W - y0;
            int idx = ly * w + lx;
            List<int> rev = new List<int>();
            while (idx >= 0)
            {
                int lxx = idx % w;
                int lyy = idx / w;
                rev.Add((y0 + lyy) * s.W + (x0 + lxx));
                idx = parent[idx];
            }
            rev.Reverse();
            return rev;
        }

        /// <summary>
        /// 拉直 + 航点输出——折线从起点经各节点中心到终点，逐点取「一眼能看到的最远点」为航点；
        /// 超容量截断或部分路径 → Path_Partial。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="nodes">节点序列。</param>
        /// <param name="from">起点（真实坐标 · 不入航点）。</param>
        /// <param name="goal_point">终点（真实坐标 / 吸附点）。</param>
        /// <param name="radius">单位半径（千分位定点 · 扫掠判据加余量）。</param>
        /// <param name="reach_goal">true = 折线末点接终点。</param>
        /// <param name="buffer">航点缓冲区。</param>
        /// <param name="partial">true = 部分路径（预算截断）。</param>
        /// <returns>寻路结果。</returns>
        private KSM_Path_Result Output_Waypoints(
            Sheet s,
            List<int> nodes,
            KSM_Point from,
            KSM_Point goal_point,
            long radius,
            bool reach_goal,
            KSM_Path_Buffer buffer,
            bool partial)
        {
            List<KSM_Point> pts = new List<KSM_Point>();
            pts.Add(from);
            for (int i = 0; i < nodes.Count; i = i + 1)
            {
                pts.Add(Node_Center(s, nodes[i]));
            }
            if (reach_goal == true)
            {
                pts.Add(goal_point);
            }
            int n = pts.Count;
            List<KSM_Point> waypoints = new List<KSM_Point>();
            int i0 = 0;
            while (i0 < n - 1)
            {
                int j = Find_Farthest_Visible(s, pts, i0, radius);
                waypoints.Add(pts[j]);
                i0 = j;
            }
            int take = waypoints.Count;
            bool truncated = false;
            if (take > KSM_Path_Buffer.Capacity)
            {
                take = KSM_Path_Buffer.Capacity;
                truncated = true;
            }
            for (int i = 0; i < take; i = i + 1)
            {
                buffer.Add(waypoints[i]);
            }
            if (take == 0)
            {
                if (partial == true)
                {
                    return KSM_Path_Result.Path_Fail_Budget;
                }
                return KSM_Path_Result.Path_Fail_Unreachable;
            }
            if (partial == true || truncated == true)
            {
                return KSM_Path_Result.Path_Partial;
            }
            KSM_Point last = waypoints[waypoints.Count - 1];
            if (last.X == goal_point.X && last.Y == goal_point.Y)
            {
                return KSM_Path_Result.Path_OK;
            }
            return KSM_Path_Result.Path_Partial;
        }

        /// <summary>线段可走判据——沿线段采样，每点以「单位半径 + 余量」做圆可站判定全程通过（clearance 快判 + 精确回落）。
        /// 余量分档：段长 ≤ 8 格取 0.25 米，跨过取 1 格；采样步长按覆盖界 2·√(R² − r²)。</summary>
        /// <param name="s">图。</param>
        /// <param name="a">线段起点。</param>
        /// <param name="b">线段终点。</param>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <returns>全程可站返回 true。</returns>
        private bool Segment_Clear(Sheet s, KSM_Point a, KSM_Point b, long radius)
        {
            long dx = b.X - a.X;
            long dy = b.Y - a.Y;
            long adx = dx < 0 ? -dx : dx;
            long ady = dy < 0 ? -dy : dy;
            long span = adx > ady ? adx : ady;
            long margin = Margin_Near;
            if (span > (long)Far_Span_Cells * _map.Cell_Size)
            {
                margin = _map.Cell_Size;
            }
            long check_radius = radius + margin;
            long step = Coverage_Step(radius, check_radius);
            int steps = (int)((span + step - 1) / step);
            if (steps < 1)
            {
                steps = 1;
            }
            for (int i = 0; i <= steps; i = i + 1)
            {
                long x = a.X + (long)((Int128)dx * i / steps);
                long y = a.Y + (long)((Int128)dy * i / steps);
                if (Point_Clear(s, x, y, check_radius, radius) == false)
                {
                    return false;
                }
            }
            return true;
        }
        /// <summary>找最远可见点——先验末点（快路径：整段可见即一次成）→ 失败再指数探跳（2 的幂逐级加倍）夹出可见区间 → 二分收口。
        /// 可见性按沿折线的单调前缀假设；返回值不小于 i0 + 1（相邻点回退语义沿用）。</summary>
        /// <param name="s">图。</param>
        /// <param name="pts">候选折线点列。</param>
        /// <param name="i0">锚点下标。</param>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <returns>航点下标（大于 i0）。</returns>
        private int Find_Farthest_Visible(Sheet s, List<KSM_Point> pts, int i0, long radius)
        {
            int last = pts.Count - 1;
            if (Segment_Clear(s, pts[i0], pts[last], radius) == true)
            {
                return last;
            }
            int lo = i0 + 1;
            int hi = last;
            int jump = 2;
            while (i0 + jump < last)
            {
                if (Segment_Clear(s, pts[i0], pts[i0 + jump], radius) == true)
                {
                    lo = i0 + jump;
                    jump = jump * 2;
                }
                else
                {
                    hi = i0 + jump;
                    break;
                }
            }
            while (hi - lo > 1)
            {
                int mid = lo + (hi - lo) / 2;
                if (Segment_Clear(s, pts[i0], pts[mid], radius) == true)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }
            return lo;
        }

        /// <summary>
        /// 取节点中心（世界坐标 · Z 恒零）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="node">节点下标。</param>
        /// <returns>节点中心点。</returns>
        private static KSM_Point Node_Center(Sheet s, int node)
        {
            int nx = node % s.W;
            int ny = node / s.W;
            long half = s.Side / 2;
            return new KSM_Point((long)nx * s.Side + half, (long)ny * s.Side + half, 0);
        }

        /// <summary>
        /// 取节点在所属簇内的局部下标。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="cx">簇 X 下标。</param>
        /// <param name="cy">簇 Y 下标。</param>
        /// <param name="cell">节点下标。</param>
        /// <returns>簇内局部下标。</returns>
        private static int Local_Index(Sheet s, int cx, int cy, int cell)
        {
            int x0 = cx * Cluster_Size;
            int y0 = cy * Cluster_Size;
            int w = Math.Min(Cluster_Size, s.W - x0);
            int lx = cell % s.W - x0;
            int ly = cell / s.W - y0;
            return ly * w + lx;
        }

        /// <summary>
        /// 终点吸附——在给定节点周围按方环由近到远找最近可站节点（固定扫描序 · 确定性）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="gx">目标节点 X 下标。</param>
        /// <param name="gy">目标节点 Y 下标。</param>
        /// <returns>可站节点下标；找不到返回 -1。</returns>
        private static int Find_Nearest_Walkable(Sheet s, int gx, int gy)
        {
            int cx = gx;
            int cy = gy;
            if (cx < 0)
            {
                cx = 0;
            }
            if (cy < 0)
            {
                cy = 0;
            }
            if (cx >= s.W)
            {
                cx = s.W - 1;
            }
            if (cy >= s.H)
            {
                cy = s.H - 1;
            }
            if (s.Walkable[cy * s.W + cx] == 1)
            {
                return cy * s.W + cx;
            }
            for (int r = 1; r <= Nearest_Limit; r = r + 1)
            {
                for (int dy = -r; dy <= r; dy = dy + 1)
                {
                    for (int dx = -r; dx <= r; dx = dx + 1)
                    {
                        int adx = dx < 0 ? -dx : dx;
                        int ady = dy < 0 ? -dy : dy;
                        if (adx != r && ady != r)
                        {
                            continue;
                        }
                        int x = cx + dx;
                        int y = cy + dy;
                        if (x < 0 || y < 0 || x >= s.W || y >= s.H)
                        {
                            continue;
                        }
                        if (s.Walkable[y * s.W + x] == 1)
                        {
                            return y * s.W + x;
                        }
                    }
                }
            }
            return -1;
        }

        /// <summary>
        /// 启发式——端点到终点节点的 octile 距离（千分位定点 · 千分位每步 1000）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="endpoint">端点下标。</param>
        /// <param name="goal_x">终点节点 X 下标。</param>
        /// <param name="goal_y">终点节点 Y 下标。</param>
        /// <returns>启发值。</returns>
        private static int Heuristic(Sheet s, int endpoint, int goal_x, int goal_y)
        {
            int cell = s.Endpoint_Cell[endpoint];
            int x = cell % s.W;
            int y = cell / s.W;
            int dx = x - goal_x;
            int dy = y - goal_y;
            if (dx < 0)
            {
                dx = -dx;
            }
            if (dy < 0)
            {
                dy = -dy;
            }
            int mn = dx < dy ? dx : dy;
            int mx = dx > dy ? dx : dy;
            return mn * Diag_Cost + (mx - mn) * Step_Cost;
        }

        /// <summary>
        /// 簇内 Dijkstra——在指定簇的节点矩形内求起点到各格的最短代价（8 向 · 直 1000 · 斜 1414 · 禁切角）。
        /// 结果写 dist（簇内局部下标 · 不可达为 Inf）；parent 非空时写前驱（起点为 -1）。
        /// </summary>
        /// <param name="s">图。</param>
        /// <param name="cx">簇 X 下标。</param>
        /// <param name="cy">簇 Y 下标。</param>
        /// <param name="start_cell">起点节点下标。</param>
        /// <param name="dist">输出——距离数组（长度 ≥ 簇内格数）。</param>
        /// <param name="parent">输出——前驱数组（可空）。</param>
        private void Local_Dijkstra(Sheet s, int cx, int cy, int start_cell, int[] dist, int[]? parent)
        {
            int x0 = cx * Cluster_Size;
            int y0 = cy * Cluster_Size;
            int w = Math.Min(Cluster_Size, s.W - x0);
            int h = Math.Min(Cluster_Size, s.H - y0);
            int n = w * h;
            for (int i = 0; i < n; i = i + 1)
            {
                dist[i] = Inf;
                if (parent != null)
                {
                    parent[i] = -1;
                }
            }
            int slx = start_cell % s.W - x0;
            int sly = start_cell / s.W - y0;
            int sidx = sly * w + slx;
            dist[sidx] = 0;
            Min_Heap heap = s.Local_Heap;
            heap.Clear();
            heap.Push(0, sidx);
            while (heap.Count > 0)
            {
                int d = 0;
                int idx = heap.Pop(out d);
                if (d != dist[idx])
                {
                    continue;
                }
                int lx = idx % w;
                int ly = idx / w;
                for (int dir = 0; dir < 8; dir = dir + 1)
                {
                    int nlx = lx + Dir_DX[dir];
                    int nly = ly + Dir_DY[dir];
                    if (nlx < 0 || nly < 0 || nlx >= w || nly >= h)
                    {
                        continue;
                    }
                    if (s.Walkable[(y0 + nly) * s.W + (x0 + nlx)] == 0)
                    {
                        continue;
                    }
                    if (Dir_DX[dir] != 0 && Dir_DY[dir] != 0)
                    {
                        if (s.Walkable[(y0 + ly) * s.W + (x0 + nlx)] == 0)
                        {
                            continue;
                        }
                        if (s.Walkable[(y0 + nly) * s.W + (x0 + lx)] == 0)
                        {
                            continue;
                        }
                    }
                    int nd = d + Dir_Cost[dir];
                    int nidx = nly * w + nlx;
                    if (nd < dist[nidx])
                    {
                        dist[nidx] = nd;
                        if (parent != null)
                        {
                            parent[nidx] = idx;
                        }
                        heap.Push(nd, nidx);
                    }
                }
            }
        }

        /// <summary>
        /// 建图——节点可通行位图（节点中心圆可站判据）+ HPA 门户抽象（端点 · 邻接 · 簇内距离）。
        /// </summary>
        /// <param name="tier">档位（0 S / 1 M / 2 L）。</param>
        /// <param name="allowed">通行能力。</param>
        /// <returns>图。</returns>
        private Sheet Build_Sheet(int tier, Pass_Level allowed)
        {
            long t_start = Stopwatch.GetTimestamp();
            long cell = _map.Cell_Size;
            long side;
            long tier_radius;
            int w;
            int h;
            if (tier == 0)
            {
                side = cell / 2;
                tier_radius = Radius_S;
                w = _map.Size_X * 2;
                h = _map.Size_Y * 2;
            }
            else if (tier == 1)
            {
                side = cell;
                tier_radius = Radius_M;
                w = _map.Size_X;
                h = _map.Size_Y;
            }
            else
            {
                side = cell * 2;
                tier_radius = Radius_L;
                w = (_map.Size_X + 1) / 2;
                h = (_map.Size_Y + 1) / 2;
            }
            Sheet s = new Sheet();
            s.Tier = tier;
            s.Side = side;
            s.Tier_Radius = tier_radius;
            s.Allowed = allowed;
            s.W = w;
            s.H = h;
            s.Walkable = new byte[w * h];
            s.Clearance = Get_Clearance(allowed);
            long half = side / 2;
            for (int ny = 0; ny < h; ny = ny + 1)
            {
                long cy = (long)ny * side + half;
                for (int nx = 0; nx < w; nx = nx + 1)
                {
                    long cx = (long)nx * side + half;
                    if (Point_Clear(s, cx, cy, tier_radius, tier_radius) == true)
                    {
                        s.Walkable[ny * w + nx] = 1;
                    }
                }
            }
            long t_bitmap = Stopwatch.GetTimestamp();
            int scratch = Cluster_Size * Cluster_Size;
            s.Dist_A = new int[scratch];
            s.Dist_G = new int[scratch];
            s.Parent_A = new int[scratch];
            s.Local_Heap = new Min_Heap();
            s.Heap = new Min_Heap();
            Build_Hpa(s);
            long t_end = Stopwatch.GetTimestamp();
            _timing.Build_Bitmap_Us = Ticks_To_Us(t_bitmap - t_start);
            _timing.Build_Hpa_Us = Ticks_To_Us(t_end - t_bitmap);
            _timing.Build_Total_Us = Ticks_To_Us(t_end - t_start);
            return s;
        }

        /// <summary>
        /// HPA 门户抽象——扫描簇界上的连续可通段得门户 → 端点表 → 邻接表（跨簇 1 步 + 簇内全对距离）。
        /// </summary>
        /// <param name="s">图（就地填充门户与邻接字段）。</param>
        private void Build_Hpa(Sheet s)
        {
            int cw = (s.W + Cluster_Size - 1) / Cluster_Size;
            int ch = (s.H + Cluster_Size - 1) / Cluster_Size;
            s.Cluster_W = cw;
            s.Cluster_H = ch;
            s.Cluster_Open = new bool[cw * ch];
            for (int oy = 0; oy < ch; oy = oy + 1)
            {
                int oy0 = oy * Cluster_Size;
                int oy1 = Math.Min(oy0 + Cluster_Size, s.H);
                for (int ox = 0; ox < cw; ox = ox + 1)
                {
                    int ox0 = ox * Cluster_Size;
                    int ox1 = Math.Min(ox0 + Cluster_Size, s.W);
                    bool open = true;
                    for (int y = oy0; y < oy1; y = y + 1)
                    {
                        for (int x = ox0; x < ox1; x = x + 1)
                        {
                            if (s.Walkable[y * s.W + x] == 0)
                            {
                                open = false;
                            }
                        }
                    }
                    s.Cluster_Open[oy * cw + ox] = open;
                }
            }
            List<int> pa = new List<int>();
            List<int> pb = new List<int>();
            List<int> pca = new List<int>();
            List<int> pcb = new List<int>();
            for (int cx = 0; cx < cw - 1; cx = cx + 1)
            {
                int xl = (cx + 1) * Cluster_Size - 1;
                int xr = xl + 1;
                for (int cy = 0; cy < ch; cy = cy + 1)
                {
                    int y0 = cy * Cluster_Size;
                    int y1 = Math.Min(y0 + Cluster_Size, s.H);
                    int run_start = -1;
                    for (int y = y0; y <= y1; y = y + 1)
                    {
                        bool cross = false;
                        if (y < y1)
                        {
                            cross = s.Walkable[y * s.W + xl] == 1 && s.Walkable[y * s.W + xr] == 1;
                        }
                        if (cross == true)
                        {
                            if (run_start < 0)
                            {
                                run_start = y;
                            }
                        }
                        else if (run_start >= 0)
                        {
                            int mid = (run_start + y - 1) / 2;
                            pa.Add(mid * s.W + xl);
                            pb.Add(mid * s.W + xr);
                            pca.Add(cy * cw + cx);
                            pcb.Add(cy * cw + cx + 1);
                            run_start = -1;
                        }
                    }
                }
            }
            for (int cy = 0; cy < ch - 1; cy = cy + 1)
            {
                int yb = (cy + 1) * Cluster_Size - 1;
                int yt = yb + 1;
                for (int cx = 0; cx < cw; cx = cx + 1)
                {
                    int x0 = cx * Cluster_Size;
                    int x1 = Math.Min(x0 + Cluster_Size, s.W);
                    int run_start = -1;
                    for (int x = x0; x <= x1; x = x + 1)
                    {
                        bool cross = false;
                        if (x < x1)
                        {
                            cross = s.Walkable[yb * s.W + x] == 1 && s.Walkable[yt * s.W + x] == 1;
                        }
                        if (cross == true)
                        {
                            if (run_start < 0)
                            {
                                run_start = x;
                            }
                        }
                        else if (run_start >= 0)
                        {
                            int mid = (run_start + x - 1) / 2;
                            pa.Add(yb * s.W + mid);
                            pb.Add(yt * s.W + mid);
                            pca.Add(cy * cw + cx);
                            pcb.Add((cy + 1) * cw + cx);
                            run_start = -1;
                        }
                    }
                }
            }
            int portal_count = pa.Count;
            s.Endpoint_Count = portal_count * 2;
            s.Endpoint_Cell = new int[s.Endpoint_Count];
            s.Endpoint_Cluster = new int[s.Endpoint_Count];
            for (int p = 0; p < portal_count; p = p + 1)
            {
                s.Endpoint_Cell[p * 2] = pa[p];
                s.Endpoint_Cluster[p * 2] = pca[p];
                s.Endpoint_Cell[p * 2 + 1] = pb[p];
                s.Endpoint_Cluster[p * 2 + 1] = pcb[p];
            }
            int cluster_count = cw * ch;
            int[] counts = new int[cluster_count];
            for (int e = 0; e < s.Endpoint_Count; e = e + 1)
            {
                counts[s.Endpoint_Cluster[e]] = counts[s.Endpoint_Cluster[e]] + 1;
            }
            s.Cluster_Ep_Start = new int[cluster_count + 1];
            int running = 0;
            for (int c = 0; c < cluster_count; c = c + 1)
            {
                s.Cluster_Ep_Start[c] = running;
                running = running + counts[c];
            }
            s.Cluster_Ep_Start[cluster_count] = running;
            s.Cluster_Ep_Items = new int[s.Endpoint_Count];
            int[] cursor = new int[cluster_count];
            for (int e = 0; e < s.Endpoint_Count; e = e + 1)
            {
                int c = s.Endpoint_Cluster[e];
                s.Cluster_Ep_Items[s.Cluster_Ep_Start[c] + cursor[c]] = e;
                cursor[c] = cursor[c] + 1;
            }
            List<int> head = new List<int>(s.Endpoint_Count);
            for (int i = 0; i < s.Endpoint_Count; i = i + 1)
            {
                head.Add(-1);
            }
            List<int> to = new List<int>();
            List<int> cost = new List<int>();
            List<int> next = new List<int>();
            for (int p = 0; p < portal_count; p = p + 1)
            {
                Add_Edge(head, to, cost, next, p * 2, p * 2 + 1, Step_Cost);
                Add_Edge(head, to, cost, next, p * 2 + 1, p * 2, Step_Cost);
            }
            int[] dist = new int[Cluster_Size * Cluster_Size];
            for (int c = 0; c < cluster_count; c = c + 1)
            {
                int st = s.Cluster_Ep_Start[c];
                int en = s.Cluster_Ep_Start[c + 1];
                if (en - st == 0)
                {
                    continue;
                }
                int cx = c % cw;
                int cy = c / cw;
                for (int i = st; i < en; i = i + 1)
                {
                    int e = s.Cluster_Ep_Items[i];
                    if (s.Cluster_Open[c] == true)
                    {
                        Fill_Open_Distances(s, cx, cy, s.Endpoint_Cell[e], dist);
                    }
                    else
                    {
                        Local_Dijkstra(s, cx, cy, s.Endpoint_Cell[e], dist, null);
                    }
                    for (int j = st; j < en; j = j + 1)
                    {
                        int f = s.Cluster_Ep_Items[j];
                        if (f == e)
                        {
                            continue;
                        }
                        int li = Local_Index(s, cx, cy, s.Endpoint_Cell[f]);
                        if (dist[li] < Inf)
                        {
                            Add_Edge(head, to, cost, next, e, f, dist[li]);
                        }
                    }
                }
            }
            s.Adj_Head = head.ToArray();
            s.Adj_To = to.ToArray();
            s.Adj_Cost = cost.ToArray();
            s.Adj_Next = next.ToArray();
            s.Abs_G = new int[s.Endpoint_Count];
            s.Abs_F = new int[s.Endpoint_Count];
            s.Abs_Parent = new int[s.Endpoint_Count];
            s.Abs_Closed = new int[s.Endpoint_Count];
            s.Goal_Cost = new int[s.Endpoint_Count];
            s.Goal_Stamp = new int[s.Endpoint_Count];
            s.Query_Stamp = 0;
        }

        /// <summary>
        /// 邻接表加一条有向边（头插法）。
        /// </summary>
        /// <param name="head">邻接表头（按端点下标）。</param>
        /// <param name="to">边目标列表。</param>
        /// <param name="cost">边代价列表。</param>
        /// <param name="next">同端点的下一条边下标。</param>
        /// <param name="from">边起点端点。</param>
        /// <param name="target">边终点端点。</param>
        /// <param name="edge_cost">边代价。</param>
        private static void Add_Edge(List<int> head, List<int> to, List<int> cost, List<int> next, int from, int target, int edge_cost)
        {
            to.Add(target);
            cost.Add(edge_cost);
            next.Add(head[from]);
            head[from] = to.Count - 1;
        }

        /// <summary>
        /// 一张寻路图——一档 × 一种通行能力的节点位图 + HPA 抽象 + 查询工作区。
        /// </summary>
        private sealed class Sheet
        {
            /// <summary>
            /// 档位（0 S / 1 M / 2 L）。
            /// </summary>
            public int Tier;

            /// <summary>
            /// 节点边长（千分位定点）。
            /// </summary>
            public long Side;

            /// <summary>
            /// 档半径（千分位定点 · 可通行判据用的上界）。
            /// </summary>
            public long Tier_Radius;

            /// <summary>
            /// 通行能力。
            /// </summary>
            public Pass_Level Allowed;

            /// <summary>
            /// 节点网格宽（节点数）。
            /// </summary>
            public int W;

            /// <summary>
            /// 节点网格高（节点数）。
            /// </summary>
            public int H;

            /// <summary>
            /// 可通行位图（1 = 可站 · 0 = 不可站）。
            /// </summary>
            public byte[] Walkable = Array.Empty<byte>();

            /// <summary>
            /// clearance 距离场（按通行能力共享 · 可能为空）。
            /// </summary>
            public KSM_Clearance_Field? Clearance = null;

            /// <summary>
            /// 簇全可走标志（下标 = 簇下标 · true = 该簇全部节点可走）。
            /// </summary>
            public bool[] Cluster_Open = Array.Empty<bool>();

            /// <summary>
            /// 簇网格宽。
            /// </summary>
            public int Cluster_W;

            /// <summary>
            /// 簇网格高。
            /// </summary>
            public int Cluster_H;

            /// <summary>
            /// 端点总数（= 门户数 × 2）。
            /// </summary>
            public int Endpoint_Count;

            /// <summary>
            /// 端点对应的节点下标。
            /// </summary>
            public int[] Endpoint_Cell = Array.Empty<int>();

            /// <summary>
            /// 端点所属簇下标。
            /// </summary>
            public int[] Endpoint_Cluster = Array.Empty<int>();

            /// <summary>
            /// 各簇端点在 Cluster_Ep_Items 的起始偏移（长度 = 簇数 + 1）。
            /// </summary>
            public int[] Cluster_Ep_Start = Array.Empty<int>();

            /// <summary>
            /// 按簇归组的端点列表。
            /// </summary>
            public int[] Cluster_Ep_Items = Array.Empty<int>();

            /// <summary>
            /// 邻接表头（按端点下标 · -1 = 无边）。
            /// </summary>
            public int[] Adj_Head = Array.Empty<int>();

            /// <summary>
            /// 邻接边目标端点。
            /// </summary>
            public int[] Adj_To = Array.Empty<int>();

            /// <summary>
            /// 邻接边代价。
            /// </summary>
            public int[] Adj_Cost = Array.Empty<int>();

            /// <summary>
            /// 同端点的下一条邻接边下标。
            /// </summary>
            public int[] Adj_Next = Array.Empty<int>();

            /// <summary>
            /// 簇内 Dijkstra 距离缓冲（起点簇用）。
            /// </summary>
            public int[] Dist_A = Array.Empty<int>();

            /// <summary>
            /// 簇内 Dijkstra 距离缓冲（终点簇用）。
            /// </summary>
            public int[] Dist_G = Array.Empty<int>();

            /// <summary>
            /// 簇内 Dijkstra 前驱缓冲。
            /// </summary>
            public int[] Parent_A = Array.Empty<int>();

            /// <summary>
            /// 抽象 A* 的 g 值。
            /// </summary>
            public int[] Abs_G = Array.Empty<int>();

            /// <summary>
            /// 抽象 A* 的 f 值。
            /// </summary>
            public int[] Abs_F = Array.Empty<int>();

            /// <summary>
            /// 抽象 A* 的父端点（-1 = 种子）。
            /// </summary>
            public int[] Abs_Parent = Array.Empty<int>();

            /// <summary>
            /// 抽象 A* 的关闭戳（等于当前查询戳 = 已关闭）。
            /// </summary>
            public int[] Abs_Closed = Array.Empty<int>();

            /// <summary>
            /// 终点簇端点 → 终点的簇内代价。
            /// </summary>
            public int[] Goal_Cost = Array.Empty<int>();

            /// <summary>
            /// 终点代价的查询戳（等于当前查询戳 = 有效）。
            /// </summary>
            public int[] Goal_Stamp = Array.Empty<int>();

            /// <summary>
            /// 查询戳——每次查询自增。
            /// </summary>
            public int Query_Stamp;

            /// <summary>
            /// 抽象 A* 的堆。
            /// </summary>
            public Min_Heap Heap = new Min_Heap();

            /// <summary>
            /// 簇内 Dijkstra 的堆。
            /// </summary>
            public Min_Heap Local_Heap = new Min_Heap();
        }

        /// <summary>
        /// 最小堆（int 键 + int 值）——数组实现 · 不清零复用。
        /// </summary>
        private sealed class Min_Heap
        {
            /// <summary>
            /// 键数组（堆序）。
            /// </summary>
            private int[] _key = new int[16];

            /// <summary>
            /// 值数组（与键同下标）。
            /// </summary>
            private int[] _val = new int[16];

            /// <summary>
            /// 当前元素数。
            /// </summary>
            private int _count;

            /// <summary>
            /// 当前元素数。
            /// </summary>
            public int Count
            {
                get
                {
                    return _count;
                }
            }

            /// <summary>
            /// 清空堆。
            /// </summary>
            public void Clear()
            {
                _count = 0;
            }

            /// <summary>
            /// 入堆。
            /// </summary>
            /// <param name="key">键（越小越先出）。</param>
            /// <param name="val">值。</param>
            public void Push(int key, int val)
            {
                if (_count == _key.Length)
                {
                    int[] nk = new int[_count * 2];
                    int[] nv = new int[_count * 2];
                    Array.Copy(_key, nk, _count);
                    Array.Copy(_val, nv, _count);
                    _key = nk;
                    _val = nv;
                }
                int i = _count;
                _count = _count + 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (_key[p] <= key)
                    {
                        break;
                    }
                    _key[i] = _key[p];
                    _val[i] = _val[p];
                    i = p;
                }
                _key[i] = key;
                _val[i] = val;
            }

            /// <summary>
            /// 取堆顶键（堆非空时调用）。
            /// </summary>
            /// <returns>最小键。</returns>
            public int Peek_Key()
            {
                return _key[0];
            }

            /// <summary>
            /// 出堆。
            /// </summary>
            /// <param name="key">输出——弹出元素的键。</param>
            /// <returns>弹出元素的值。</returns>
            public int Pop(out int key)
            {
                key = _key[0];
                int result = _val[0];
                _count = _count - 1;
                if (_count > 0)
                {
                    int k = _key[_count];
                    int v = _val[_count];
                    int i = 0;
                    while (true)
                    {
                        int c = i * 2 + 1;
                        if (c >= _count)
                        {
                            break;
                        }
                        if (c + 1 < _count && _key[c + 1] < _key[c])
                        {
                            c = c + 1;
                        }
                        if (_key[c] >= k)
                        {
                            break;
                        }
                        _key[i] = _key[c];
                        _val[i] = _val[c];
                        i = c;
                    }
                    _key[i] = k;
                    _val[i] = v;
                }
                return result;
            }
        }
    }
}
