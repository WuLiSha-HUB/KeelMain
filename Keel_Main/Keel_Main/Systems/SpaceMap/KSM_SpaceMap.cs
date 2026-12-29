using System;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 空间地图系统——静态可通行网格的唯一持有者，对外提供通行等级、可站判定与世界范围查询（寻路可达）。
    /// 2026-12-25 全局判定面转 3D：位置真相源归 3D 胶囊体，本系统退化为寻路可达——不再持有实体占位。
    /// 它不推进世界：不积分速度、不决定实体存亡、不写回宿主意图。
    /// </summary>
    public sealed class KSM_SpaceMap : I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "space.map";

        /// <summary>
        /// 地图数据集——装配期注入，含格距、边长与可通行网格。
        /// </summary>
        private readonly KSM_Map_Data _map;

        /// <summary>
        /// 内核入口——只为出声（日志出口在 <c>I_Core.Log</c>）；未绑定时告警无处可写，功能不受影响。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 寻路查询——懒建（首次寻路才建 · 自持预计算图与工作区）。
        /// </summary>
        private KSM_Path_Query? _path_query;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造空间地图系统。
        /// </summary>
        /// <param name="map">地图数据集；null 即抛异常。</param>
        public KSM_SpaceMap(KSM_Map_Data map)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            _map = map;
        }

        /// <summary>
        /// 本成员的块规格——退化后无数据块（实体占位已移交 3D 胶囊体），返回空数组。
        /// </summary>
        /// <returns>空块规格数组。</returns>
        public static KSM_Block_Spec[] Get_Block_Spec()
        {
            return Array.Empty<KSM_Block_Spec>();
        }

        /// <summary>
        /// 绑定内核入口——装配层在双方创建后调用；日志出声经 <c>I_Core.Log</c>。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public void Bind_Core(I_Core core)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            _core = core;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "KSM_SpaceMap";
            }
        }

        /// <summary>
        /// 实例号——创建后不变。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——创建后不变。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径调用；重复写入即拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0 || _type_id != 0)
            {
                return;
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本单元响应的指令码清单——空间地图不接受指令，全部动作走公开方法。
        /// </summary>
        /// <returns>空清单。</returns>
        public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——空间地图无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧 Tick——退化后无自有工作（查询按需调用）。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            return;
        }

        /// <summary>
        /// 单元信息串——空间地图不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——对外表现由实体壳承担，系统保持内敛，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 地图世界宽度（千分位定点）——X 坐标域为 [0, 世界宽度)。
        /// </summary>
        /// <returns>世界宽度。</returns>
        public long Get_World_Extent_X()
        {
            return _map.World_Extent_X;
        }

        /// <summary>
        /// 地图世界高度（千分位定点）——Y 坐标域为 [0, 世界高度)。
        /// </summary>
        /// <returns>世界高度。</returns>
        public long Get_World_Extent_Y()
        {
            return _map.World_Extent_Y;
        }

        /// <summary>
        /// 取子格通行等级——越界返回 Block_Exist。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        public Pass_Level Get_Pass_Level(int sx, int sy)
        {
            return _map.Get_Pass_Level(sx, sy);
        }

        /// <summary>
        /// 圆形区域是否可站——子格通行等级 × 实体通行能力（walk / fly）。
        /// walk：仅 Pass_Free 可站；fly：Pass_Free 与 Block_Walk 可站；Block_Fly / Block_Exist 皆挡。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="pass_level">通行能力（walk / fly）；其余值按 walk 处理并出声。</param>
        /// <returns>可站返回 true。</returns>
        public bool Can_Stand(KSM_Point center, long radius, string pass_level)
        {
            Pass_Level allowed = Parse_Allowed(pass_level);
            return KSM_Grid_Query.Can_Stand(_map, center, radius, allowed);
        }

        /// <summary>
        /// 移动解析——按静态网格求各轴允许位移（子格通行等级 × 实体通行能力）；只返回结果，不写回任何状态。
        /// </summary>
        /// <param name="from">起点。</param>
        /// <param name="dx">期望的平面 X 位移（千分位定点）。</param>
        /// <param name="dy">期望的平面 Y 位移（千分位定点）。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="pass_level">通行能力（walk / fly）。</param>
        /// <param name="out_dx">实际允许的 X 位移。</param>
        /// <param name="out_dy">实际允许的 Y 位移。</param>
        /// <returns>移动结果。</returns>
        public KSM_Move_Result Resolve_Move(
            KSM_Point from,
            long dx,
            long dy,
            long radius,
            string pass_level,
            out long out_dx,
            out long out_dy)
        {
            Pass_Level allowed = Parse_Allowed(pass_level);
            return KSM_Grid_Query.Resolve_Move(_map, from, dx, dy, radius, allowed, out out_dx, out out_dy);
        }

        /// <summary>
        /// 寻路——静态网格寻路（三半径档 · HPA 两层 · 航点输出）；结果写入调用方缓冲区。
        /// </summary>
        /// <param name="from">起点（世界坐标 · 千分位定点）。</param>
        /// <param name="to">终点（世界坐标 · 千分位定点）。</param>
        /// <param name="radius">单位半径（千分位定点）。</param>
        /// <param name="pass_level">通行能力（walk / fly）；其余值按 walk 处理并出声。</param>
        /// <param name="budget">搜索预算（扩展节点上限）。</param>
        /// <param name="buffer">航点缓冲区（调用方持有）。</param>
        /// <returns>寻路结果。</returns>
        public KSM_Path_Result Find_Path(
            KSM_Point from,
            KSM_Point to,
            long radius,
            string pass_level,
            int budget,
            KSM_Path_Buffer buffer)
        {
            if (_path_query == null)
            {
                _path_query = new KSM_Path_Query(_map);
            }
            Pass_Level allowed = Parse_Allowed(pass_level);
            return _path_query.Find_Path(from, to, radius, allowed, budget, buffer);
        }

        /// <summary>
        /// 通行能力串解析——walk → Pass_Free · fly → Block_Walk · 未知值按 walk 处理并出声。
        /// </summary>
        /// <param name="pass_level">通行能力串。</param>
        /// <returns>通行能力枚举。</returns>
        private Pass_Level Parse_Allowed(string pass_level)
        {
            if (string.Equals(pass_level, "fly", StringComparison.Ordinal) == true)
            {
                return Pass_Level.Block_Walk;
            }
            if (string.Equals(pass_level, "walk", StringComparison.Ordinal) == true)
            {
                return Pass_Level.Pass_Free;
            }
            Write_Log(Log_Levels.Log_Level_Warn, "可站判定收到未知通行能力 ｜ pass_level=" + pass_level + " ｜ 按 walk 处理");
            return Pass_Level.Pass_Free;
        }

        /// <summary>
        /// 取地面高度（千分位定点）——世界坐标 (x, y) 处四顶点双线性插值；越界返回 0 并出声。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        public long Get_Ground_Z(long x, long y)
        {
            if (x < 0 || y < 0 || x >= _map.World_Extent_X || y >= _map.World_Extent_Y)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "地面高度越界 ｜ x=" + x.ToString() + " ｜ y=" + y.ToString() + " ｜ 返回 0");
                return 0;
            }
            return _map.Get_Ground_Z(x, y);
        }

        /// <summary>
        /// 取地面坡度（千分比 · 1000 = 1:1）——世界坐标 (x, y) 处双线性插值；越界写出 0 并出声。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        public void Get_Ground_Slope(long x, long y, out long slope_x, out long slope_y)
        {
            if (x < 0 || y < 0 || x >= _map.World_Extent_X || y >= _map.World_Extent_Y)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "地面坡度越界 ｜ x=" + x.ToString() + " ｜ y=" + y.ToString() + " ｜ 写出 0");
                slope_x = 0;
                slope_y = 0;
                return;
            }
            _map.Get_Ground_Slope(x, y, out slope_x, out slope_y);
        }

        /// <summary>
        /// 写一条日志——内核入口未绑定时无处可写，静默丢弃（功能不受影响，装配期已强制绑定）。
        /// </summary>
        /// <param name="level">日志等级。</param>
        /// <param name="context">日志正文。</param>
        private void Write_Log(int level, string context)
        {
            if (_core == null)
            {
                return;
            }
            _core.Log.Log_Write(level, "space.map", context);
        }
    }
}
