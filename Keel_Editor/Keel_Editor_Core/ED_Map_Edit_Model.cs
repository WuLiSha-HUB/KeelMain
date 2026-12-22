using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 地图编辑模型——`I_Map` 三层格点数据的可写副本（CLI 与 GUI 共用，零 Godot）。
    /// 设计正文 → `docs/editor.md` §十四；装载走 `I_Map` 只读面逐点拷入（1024² 实测 ~25 ms）。
    /// 三层副本按文件同形打包存放：通行 2 bit/子格 · 地形半字节 · 高度 int16 存储单位（×250 还原千分位）。
    /// 🔴 不构造内核实例（不得出现 `K_Core` / `Open_Session` / `Create_*`，门禁由 `cli check` 扫描）。
    /// </summary>
    public sealed class ED_Map_Edit_Model
    {
        /// <summary>
        /// 地图名——仅标识，写回头段用。
        /// </summary>
        private readonly string _name;

        /// <summary>
        /// 横向格数。
        /// </summary>
        private readonly int _size_x;

        /// <summary>
        /// 纵向格数。
        /// </summary>
        private readonly int _size_y;

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        private readonly int _cell_size;

        /// <summary>
        /// 通行等级图——子格分辨率，每子格 2 bit、位序自低位起；行宽 `Size_X` 字节、行数 `Size_Y × 4`。
        /// </summary>
        private readonly byte[] _pass;

        /// <summary>
        /// 地形半字节表——每行 `((Size_X + 1) / 2)` 字节，低半字节为偶数列、高半字节为奇数列。
        /// </summary>
        private readonly byte[] _terrain;

        /// <summary>
        /// 顶点高度——原始 int16 存储单位（×250 = 千分位定点），行主序，尺寸 `(Size_X + 1) × (Size_Y + 1)`。
        /// </summary>
        private readonly short[] _height;

        /// <summary>
        /// 地形键表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly string[] _terrain_keys;

        /// <summary>
        /// 地形图集索引表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly int[] _terrain_atlas;

        /// <summary>
        /// 地形通行代价表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly int[] _terrain_cost;

        /// <summary>
        /// 地形可建造表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly bool[] _terrain_buildable;

        /// <summary>
        /// 通行等级图子格行字节数（= Size_X）。
        /// </summary>
        private readonly int _pass_stride;

        /// <summary>
        /// 地形行字节数（= (Size_X + 1) / 2）。
        /// </summary>
        private readonly int _terrain_stride;

        /// <summary>
        /// 顶点行长度（= Size_X + 1）。
        /// </summary>
        private readonly int _vertex_stride;
        /// <summary>
        /// 钳制次数——写面把高度值钳到 ±32767 的累计次数。
        /// </summary>
        private int _clamp_count;
        /// <summary>
        /// 拒绝次数——写面越界被拒的累计次数。
        /// </summary>
        private int _reject_count;
        /// <summary>
        /// 最近一次拒绝或钳制的原因——正常写入或尚未出错时为空串。
        /// </summary>
        private string _last_error;

        /// <summary>
        /// 构造一份已拷贝的地图副本——只允许 <see cref="From"/> 拷贝完成后调用。
        /// </summary>
        /// <param name="name">地图名。</param>
        /// <param name="size_x">横向格数。</param>
        /// <param name="size_y">纵向格数。</param>
        /// <param name="cell_size">格距（千分位定点）。</param>
        /// <param name="pass">通行等级图（2 bit 打包）。</param>
        /// <param name="terrain">地形半字节表。</param>
        /// <param name="height">顶点高度原始 int16。</param>
        /// <param name="terrain_keys">地形键表。</param>
        /// <param name="terrain_atlas">地形图集索引表。</param>
        /// <param name="terrain_cost">地形通行代价表。</param>
        /// <param name="terrain_buildable">地形可建造表。</param>
        private ED_Map_Edit_Model(string name, int size_x, int size_y, int cell_size, byte[] pass, byte[] terrain, short[] height, string[] terrain_keys, int[] terrain_atlas, int[] terrain_cost, bool[] terrain_buildable)
        {
            _name = name;
            _size_x = size_x;
            _size_y = size_y;
            _cell_size = cell_size;
            _pass = pass;
            _terrain = terrain;
            _height = height;
            _terrain_keys = terrain_keys;
            _terrain_atlas = terrain_atlas;
            _terrain_cost = terrain_cost;
            _terrain_buildable = terrain_buildable;
            _pass_stride = size_x;
            _terrain_stride = (size_x + 1) / 2;
            _vertex_stride = size_x + 1;
            _clamp_count = 0;
            _reject_count = 0;
            _last_error = string.Empty;
        }

        /// <summary>
        /// 从只读装载面拷入可写副本——装载面保持只读，本模型是它的编辑态投影。
        /// 三层逐点经 `I_Map` 接口拷入（装载形态实测依据 → `docs/editor.md` §14.2）。
        /// </summary>
        /// <param name="map">地图只读查询面。</param>
        /// <returns>地图编辑模型。</returns>
        public static ED_Map_Edit_Model From(I_Map map)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int cell_size = map.Cell_Size;

            int sub_nx = size_x * I_Map.Sub_Per_Cell;
            int sub_ny = size_y * I_Map.Sub_Per_Cell;
            byte[] pass = new byte[size_x * size_y * I_Map.Sub_Per_Cell];
            for (int sy = 0; sy < sub_ny; sy = sy + 1)
            {
                int row = sy * size_x;
                for (int sx = 0; sx < sub_nx; sx = sx + 1)
                {
                    int level = (int)map.Get_Pass_Level(sx, sy) & 3;
                    int offset = row + (sx >> 2);
                    pass[offset] = (byte)(pass[offset] | (level << ((sx & 3) * 2)));
                }
            }

            int terrain_stride = (size_x + 1) / 2;
            byte[] terrain = new byte[terrain_stride * size_y];
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                int row = gy * terrain_stride;
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int terrain_id = map.Get_Terrain(gx, gy) & 0x0F;
                    int offset = row + (gx >> 1);
                    if ((gx & 1) == 0)
                    {
                        terrain[offset] = (byte)(terrain[offset] | terrain_id);
                    }
                    else
                    {
                        terrain[offset] = (byte)(terrain[offset] | (terrain_id << 4));
                    }
                }
            }

            int vertex_stride = size_x + 1;
            short[] height = new short[vertex_stride * (size_y + 1)];
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                int row = vy * vertex_stride;
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int value = map.Get_Vertex_Height(vx, vy) / Format_Keys.Height_Store_Unit;
                    height[row + vx] = (short)value;
                }
            }

            int terrain_count = map.Terrain_Count;
            string[] terrain_keys = new string[terrain_count];
            int[] terrain_atlas = new int[terrain_count];
            int[] terrain_cost = new int[terrain_count];
            bool[] terrain_buildable = new bool[terrain_count];
            for (int i = 0; i < terrain_count; i = i + 1)
            {
                int terrain_id = i + 1;
                terrain_keys[i] = map.Get_Terrain_Key(terrain_id);
                terrain_atlas[i] = map.Get_Terrain_Atlas(terrain_id);
                terrain_cost[i] = map.Get_Terrain_Cost(terrain_id);
                terrain_buildable[i] = map.Get_Terrain_Buildable(terrain_id);
            }

            return new ED_Map_Edit_Model(map.Name, size_x, size_y, cell_size, pass, terrain, height, terrain_keys, terrain_atlas, terrain_cost, terrain_buildable);
        }

        /// <summary>
        /// 地图名——仅标识。
        /// </summary>
        public string Name
        {
            get
            {
                return _name;
            }
        }

        /// <summary>
        /// 横向格数。
        /// </summary>
        public int Size_X
        {
            get
            {
                return _size_x;
            }
        }

        /// <summary>
        /// 纵向格数。
        /// </summary>
        public int Size_Y
        {
            get
            {
                return _size_y;
            }
        }

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        public int Cell_Size
        {
            get
            {
                return _cell_size;
            }
        }

        /// <summary>
        /// 地形种类数——地形号取值域为 1..Terrain_Count。
        /// </summary>
        public int Terrain_Count
        {
            get
            {
                return _terrain_keys.Length;
            }
        }
        /// <summary>
        /// 钳制次数——写面把高度值钳到 ±32767 的累计次数。
        /// </summary>
        public int Clamp_Count
        {
            get
            {
                return _clamp_count;
            }
        }
        /// <summary>
        /// 拒绝次数——写面越界被拒的累计次数。
        /// </summary>
        public int Reject_Count
        {
            get
            {
                return _reject_count;
            }
        }
        /// <summary>
        /// 最近一次拒绝或钳制的原因——正常写入或尚未出错时为空串。
        /// </summary>
        public string Last_Error
        {
            get
            {
                return _last_error;
            }
        }

        /// <summary>
        /// 格子是否落在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Grid(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= _size_x || gy >= _size_y)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 子格是否落在图内——子格坐标域为 [0, Size_X × 4) × [0, Size_Y × 4)。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Sub_Grid(int sx, int sy)
        {
            if (sx < 0 || sy < 0 || sx >= _size_x * I_Map.Sub_Per_Cell || sy >= _size_y * I_Map.Sub_Per_Cell)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 格点是否落在图内——格点坐标域为 [0, Size_X] × [0, Size_Y]（含边界）。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Vertex_Grid(int vx, int vy)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 取子格通行等级——越界返回 Block_Exist（语义同 `I_Map`）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        public Pass_Level Get_Pass_Level(int sx, int sy)
        {
            if (Is_In_Sub_Grid(sx, sy) == false)
            {
                return Pass_Level.Block_Exist;
            }
            int offset = sy * _pass_stride + (sx >> 2);
            int shift = (sx & 3) * 2;
            return (Pass_Level)((_pass[offset] >> shift) & 3);
        }

        /// <summary>
        /// 取格子的地形编号——越界返回 0（语义同 `I_Map`）。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号（1 起）；越界或未铺设返回 0。</returns>
        public int Get_Terrain(int gx, int gy)
        {
            if (Is_In_Grid(gx, gy) == false)
            {
                return 0;
            }
            int offset = gy * _terrain_stride + (gx >> 1);
            byte cell = _terrain[offset];
            if ((gx & 1) == 0)
            {
                return cell & 0x0F;
            }
            return (cell >> 4) & 0x0F;
        }

        /// <summary>
        /// 取地形键（只读转自装载面）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>地形键；编号无效返回空串。</returns>
        public string Get_Terrain_Key(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrain_keys.Length)
            {
                return string.Empty;
            }
            return _terrain_keys[terrain_id - 1];
        }

        /// <summary>
        /// 取地形图集索引（只读转自装载面）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        public int Get_Terrain_Atlas(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrain_atlas.Length)
            {
                return 0;
            }
            return _terrain_atlas[terrain_id - 1];
        }

        /// <summary>
        /// 取地形通行代价（只读转自装载面）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>通行代价；编号无效返回 0。</returns>
        public int Get_Terrain_Cost(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrain_cost.Length)
            {
                return 0;
            }
            return _terrain_cost[terrain_id - 1];
        }

        /// <summary>
        /// 地形是否可建造（只读转自装载面）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>可建造返回 true；编号无效返回 false。</returns>
        public bool Get_Terrain_Buildable(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrain_buildable.Length)
            {
                return false;
            }
            return _terrain_buildable[terrain_id - 1];
        }

        /// <summary>
        /// 取格点高度（千分位定点）——越界返回 0（语义同 `I_Map`）。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度（千分位定点）。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            if (Is_In_Vertex_Grid(vx, vy) == false)
            {
                return 0;
            }
            int offset = vy * _vertex_stride + vx;
            return _height[offset] * Format_Keys.Height_Store_Unit;
        }
        /// <summary>
        /// 原子写面·高度——把一个格点写成目标值（千分位定点 ÷ 250 截断 → 钳 ±32767 → 写 int16 存储单位）。
        /// 格点图外拒绝并计数（`Reject_Count`）；钳制照常写入并计数（`Clamp_Count`）。只动目标槽位。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="height">目标高度（千分位定点，可为负）。</param>
        /// <returns>写入结果（`Edit_OK` 含钳制后写入 / `Edit_Rejected`）。</returns>
        public ED_Map_Edit_Result Set_Vertex_Height(int vx, int vy, int height)
        {
            if (Is_In_Vertex_Grid(vx, vy) == false)
            {
                _reject_count = _reject_count + 1;
                _last_error = "格点越界被拒 ｜ vx=" + vx + " ｜ vy=" + vy;
                return ED_Map_Edit_Result.Edit_Rejected;
            }
            int value = height / Format_Keys.Height_Store_Unit;
            bool clamped = false;
            if (value > short.MaxValue)
            {
                value = short.MaxValue;
                clamped = true;
            }
            else if (value < -short.MaxValue)
            {
                value = -short.MaxValue;
                clamped = true;
            }
            if (clamped == true)
            {
                _clamp_count = _clamp_count + 1;
                _last_error = "高度越界已钳制 ｜ vx=" + vx + " ｜ vy=" + vy + " ｜ height=" + height;
            }
            else
            {
                _last_error = string.Empty;
            }
            _height[vy * _vertex_stride + vx] = (short)value;
            return ED_Map_Edit_Result.Edit_OK;
        }
        /// <summary>
        /// 原子写面·通行——把一个子格的通行等级写成目标值（2 bit 位打包，只动目标槽位）。
        /// 子格图外或等级值域外拒绝并计数（`Reject_Count`），槽位保持原状。
        /// </summary>
        /// <param name="sx">子格 X 下标（0..Size_X × 4 - 1）。</param>
        /// <param name="sy">子格 Y 下标（0..Size_Y × 4 - 1）。</param>
        /// <param name="level">目标通行等级（Pass_Level 四值：0..3）。</param>
        /// <returns>写入结果（`Edit_OK` / `Edit_Rejected`）。</returns>
        public ED_Map_Edit_Result Set_Pass_Level(int sx, int sy, Pass_Level level)
        {
            if (Is_In_Sub_Grid(sx, sy) == false)
            {
                _reject_count = _reject_count + 1;
                _last_error = "子格越界被拒 ｜ sx=" + sx + " ｜ sy=" + sy;
                return ED_Map_Edit_Result.Edit_Rejected;
            }
            int code = (int)level;
            if (code < 0 || code > 3)
            {
                _reject_count = _reject_count + 1;
                _last_error = "通行等级非法被拒 ｜ sx=" + sx + " ｜ sy=" + sy + " ｜ level=" + code;
                return ED_Map_Edit_Result.Edit_Rejected;
            }
            int offset = sy * _pass_stride + (sx >> 2);
            int shift = (sx & 3) * 2;
            int mask = 3 << shift;
            _pass[offset] = (byte)((_pass[offset] & ~mask) | (code << shift));
            _last_error = string.Empty;
            return ED_Map_Edit_Result.Edit_OK;
        }
        /// <summary>
        /// 原子写面·地形——把一个格的地形编号写成目标值（半字节位打包，只动目标槽位）。
        /// 格在图外或地形编号值域外时拒绝并计数（`Reject_Count`），槽位保持原状。
        /// </summary>
        /// <param name="gx">格 X 下标（0..Size_X - 1）。</param>
        /// <param name="gy">格 Y 下标（0..Size_Y - 1）。</param>
        /// <param name="terrain_id">目标地形编号（0 = 未铺设；1..Terrain_Count）。</param>
        /// <returns>写入结果（`Edit_OK` / `Edit_Rejected`）。</returns>
        public ED_Map_Edit_Result Set_Terrain(int gx, int gy, int terrain_id)
        {
            if (Is_In_Grid(gx, gy) == false)
            {
                _reject_count = _reject_count + 1;
                _last_error = "格越界被拒 ｜ gx=" + gx + " ｜ gy=" + gy;
                return ED_Map_Edit_Result.Edit_Rejected;
            }
            if (terrain_id < 0 || terrain_id > _terrain_keys.Length)
            {
                _reject_count = _reject_count + 1;
                _last_error = "地形编号越界被拒 ｜ gx=" + gx + " ｜ gy=" + gy + " ｜ terrain_id=" + terrain_id;
                return ED_Map_Edit_Result.Edit_Rejected;
            }
            int offset = gy * _terrain_stride + (gx >> 1);
            if ((gx & 1) == 0)
            {
                _terrain[offset] = (byte)((_terrain[offset] & 0xF0) | terrain_id);
            }
            else
            {
                _terrain[offset] = (byte)((_terrain[offset] & 0x0F) | (terrain_id << 4));
            }
            _last_error = string.Empty;
            return ED_Map_Edit_Result.Edit_OK;
        }
    }
}
