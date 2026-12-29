using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 地图实现——`Kind:Map` 文件的解析结果（数据三类划分的「静态」层 → design-data.md §十）。
    /// 文件形态：ASCII 头（版本头 / 头段 KV / 地形属性表）+ `#Binary` 行之后的格点数据体。
    /// 数据体按「通行等级图（子格 2 bit）→ 地形半字节 → 顶点高度 int16」三段紧排，长度由尺寸精确推出，不匹配即拒。
    /// 加载即校验：任一不合法则整包不加载并出声，当前已装载的地图保持原状。
    /// </summary>
    internal sealed class KRT_Map : I_Map
    {
        /// <summary>
        /// 二进制段标记的字节序列长度（`#Binary`）。
        /// </summary>
        private const int Binary_Tag_Length = 7;

        /// <summary>
        /// FNV-1a 64 初始值。
        /// </summary>
        private const ulong Hash_Offset = 14695981039346656037UL;

        /// <summary>
        /// FNV-1a 64 乘子。
        /// </summary>
        private const ulong Hash_Prime = 1099511628211UL;

        /// <summary>
        /// 出声出口——延迟绑定：会话建立后由运行环境注入；绑定前失败只记 `Last_Error`。
        /// </summary>
        private I_Log? _log;

        /// <summary>
        /// 最近一次失败原因——未绑定日志时供调用方读取。
        /// </summary>
        private string _last_error = string.Empty;

        /// <summary>
        /// 地图名。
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
        /// 通行等级图——子格分辨率（Size_X × 4 列 × Size_Y × 4 行），每子格 2 bit、位序自低位起；
        /// 每子格行 <c>Size_X</c> 字节（一格宽 4 子格 × 2 bit = 1 字节）。
        /// </summary>
        private readonly byte[] _pass;

        /// <summary>
        /// 地形半字节表——每行 <c>(Size_X + 1) / 2</c> 字节，低半字节为偶数列、高半字节为奇数列。
        /// </summary>
        private readonly byte[] _terrain;

        /// <summary>
        /// 顶点高度——原始 int16，按行主序，尺寸 (Size_X + 1) × (Size_Y + 1)。
        /// </summary>
        private readonly short[] _height;

        /// <summary>
        /// 顶点坡度场 X——(Size_X + 1) × (Size_Y + 1)，千分比；装载期预计算，不进块、不进快照。
        /// </summary>
        private readonly int[] _slope_x;

        /// <summary>
        /// 顶点坡度场 Y——(Size_X + 1) × (Size_Y + 1)，千分比；装载期预计算。
        /// </summary>
        private readonly int[] _slope_y;

        /// <summary>
        /// 地形属性表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly Map_Terrain_Row[] _terrains;

        /// <summary>
        /// 文件指纹（FNV-1a 64）。
        /// </summary>
        private readonly ulong _hash;

        /// <summary>
        /// 通行等级图子格行字节数（= Size_X）。
        /// </summary>
        private readonly int _pass_stride;

        /// <summary>
        /// 地形行字节数。
        /// </summary>
        private readonly int _terrain_stride;

        /// <summary>
        /// 构造一份已解析的地图——只允许 <see cref="Load"/> 走通校验后调用。
        /// </summary>
        /// <param name="name">地图名。</param>
        /// <param name="size_x">横向格数。</param>
        /// <param name="size_y">纵向格数。</param>
        /// <param name="cell_size">格距（千分位定点）。</param>
        /// <param name="pass">通行等级图。</param>
        /// <param name="terrain">地形半字节表。</param>
        /// <param name="height">顶点高度原始值。</param>
        /// <param name="terrains">地形属性表。</param>
        /// <param name="hash">文件指纹。</param>
        private KRT_Map(string name, int size_x, int size_y, int cell_size, byte[] pass, byte[] terrain, short[] height, Map_Terrain_Row[] terrains, ulong hash)
        {
            _name = name;
            _size_x = size_x;
            _size_y = size_y;
            _cell_size = cell_size;
            _pass = pass;
            _terrain = terrain;
            _height = height;
            _terrains = terrains;
            int slope_length = (size_x + 1) * (size_y + 1);
            _slope_x = new int[slope_length];
            _slope_y = new int[slope_length];
            Build_Slopes();
            _hash = hash;
            _pass_stride = size_x;
            _terrain_stride = (size_x + 1) / 2;
        }

        /// <summary>
        /// 地形属性行——属性与每格编号分离：格子里只存编号，属性在此一处。
        /// </summary>
        private sealed class Map_Terrain_Row
        {
            /// <summary>
            /// 地形键。
            /// </summary>
            public string Terrain_Key = string.Empty;

            /// <summary>
            /// 图集索引——外观层选贴图用，逻辑层不解释。
            /// </summary>
            public int Atlas_Index;

            /// <summary>
            /// 通行代价（千分位定点）——1 格 = 1000。
            /// </summary>
            public int Move_Cost;

            /// <summary>
            /// 是否可建造。
            /// </summary>
            public bool Buildable;
        }

        /// <summary>
        /// 最近一次失败原因——成功时为空串。
        /// </summary>
        public string Last_Error
        {
            get
            {
                return _last_error;
            }
        }

        /// <summary>
        /// 绑定日志出口——会话建立后由运行环境注入；绑定前失败只记 `Last_Error`。
        /// </summary>
        /// <param name="log">日志出口。</param>
        public void Bind_Log(I_Log log)
        {
            _log = log;
        }

        /// <summary>
        /// 统一出声——有日志出口即写日志，同时记入 `Last_Error`。
        /// </summary>
        /// <param name="level">日志级别。</param>
        /// <param name="message">正文。</param>
        private void Report(int level, string message)
        {
            _last_error = message;
            if (_log != null)
            {
                _log.Log_Write(level, "KRT_Map", message);
            }
        }

        /// <summary>
        /// 地图名。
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
        /// 世界宽度（千分位定点）。
        /// </summary>
        public long World_Extent_X
        {
            get
            {
                return (long)_cell_size * _size_x;
            }
        }

        /// <summary>
        /// 世界高度（千分位定点）。
        /// </summary>
        public long World_Extent_Y
        {
            get
            {
                return (long)_cell_size * _size_y;
            }
        }

        /// <summary>
        /// 文件指纹——十六进制 16 位。
        /// </summary>
        public string Hash
        {
            get
            {
                return _hash.ToString("x16", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// 地形种类数。
        /// </summary>
        public int Terrain_Count
        {
            get
            {
                return _terrains.Length;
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
        /// 取子格通行等级——越界返回 Block_Exist（等价地图外）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        public Pass_Level Get_Pass_Level(int sx, int sy)
        {
            if (sx < 0 || sy < 0 || sx >= _size_x * I_Map.Sub_Per_Cell || sy >= _size_y * I_Map.Sub_Per_Cell)
            {
                return Pass_Level.Block_Exist;
            }
            int offset = sy * _pass_stride + (sx >> 2);
            int shift = (sx & 3) * 2;
            return (Pass_Level)((_pass[offset] >> shift) & 3);
        }

        /// <summary>
        /// 取地形编号——越界返回 0。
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
        /// 取地形键。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>地形键；编号无效返回空串。</returns>
        public string Get_Terrain_Key(int terrain_id)
        {
            Map_Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Terrain_Key;
        }

        /// <summary>
        /// 取地形图集索引。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        public int Get_Terrain_Atlas(int terrain_id)
        {
            Map_Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return 0;
            }
            return row.Atlas_Index;
        }

        /// <summary>
        /// 取地形通行代价（千分位定点）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>通行代价；编号无效返回 0。</returns>
        public int Get_Terrain_Cost(int terrain_id)
        {
            Map_Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return 0;
            }
            return row.Move_Cost;
        }

        /// <summary>
        /// 地形是否可建造。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>可建造返回 true；编号无效返回 false。</returns>
        public bool Get_Terrain_Buildable(int terrain_id)
        {
            Map_Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return false;
            }
            return row.Buildable;
        }

        /// <summary>
        /// 取格点高度（千分位定点）。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度；越界返回 0。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                return 0;
            }
            int offset = vy * (_size_x + 1) + vx;
            return _height[offset] * Format_Keys.Height_Store_Unit;
        }

        /// <summary>
        /// 取地面高度（千分位定点）——世界坐标 (x, y) 处四顶点双线性插值；越界返回 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        public long Get_Ground_Z(long x, long y)
        {
            if (x < 0 || y < 0 || x >= World_Extent_X || y >= World_Extent_Y)
            {
                return 0;
            }
            int gx = (int)(x / _cell_size);
            int gy = (int)(y / _cell_size);
            long wx = (x % _cell_size) * 1000 / _cell_size;
            long wy = (y % _cell_size) * 1000 / _cell_size;
            long h00 = Get_Vertex_Height(gx, gy);
            long h10 = Get_Vertex_Height(gx + 1, gy);
            long h01 = Get_Vertex_Height(gx, gy + 1);
            long h11 = Get_Vertex_Height(gx + 1, gy + 1);
            Int128 top = (Int128)h00 * (1000 - wx) + (Int128)h10 * wx;
            Int128 bottom = (Int128)h01 * (1000 - wx) + (Int128)h11 * wx;
            Int128 value = top * (1000 - wy) + bottom * wy;
            return (long)(value / 1000000);
        }

        /// <summary>
        /// 取地面坡度（千分比 · 1000 = 1:1）——世界坐标 (x, y) 处双线性插值；越界写出 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        public void Get_Ground_Slope(long x, long y, out long slope_x, out long slope_y)
        {
            if (x < 0 || y < 0 || x >= World_Extent_X || y >= World_Extent_Y)
            {
                slope_x = 0;
                slope_y = 0;
                return;
            }
            int gx = (int)(x / _cell_size);
            int gy = (int)(y / _cell_size);
            long wx = (x % _cell_size) * 1000 / _cell_size;
            long wy = (y % _cell_size) * 1000 / _cell_size;
            slope_x = Bilinear_I(_slope_x, gx, gy, wx, wy);
            slope_y = Bilinear_I(_slope_y, gx, gy, wx, wy);
        }

        /// <summary>
        /// 取格点坡度（千分比 · 1000 = 1:1）——读装载期预计算的坡度场；越界写出 0。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        public void Get_Vertex_Slope(int vx, int vy, out long slope_x, out long slope_y)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                slope_x = 0;
                slope_y = 0;
                return;
            }
            int offset = vy * (_size_x + 1) + vx;
            slope_x = _slope_x[offset];
            slope_y = _slope_y[offset];
        }

        /// <summary>
        /// 预计算顶点坡度场——内部顶点中心差分，边界单侧差分；坡度 = Δh × 1000 / Δx（千分比）。
        /// </summary>
        private void Build_Slopes()
        {
            int stride = _size_x + 1;
            for (int vy = 0; vy <= _size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= _size_x; vx = vx + 1)
                {
                    int i = vy * stride + vx;
                    _slope_x[i] = Calc_Slope_X(vx, vy);
                    _slope_y[i] = Calc_Slope_Y(vx, vy);
                }
            }
        }

        /// <summary>
        /// 算一个格点的 X 向坡度（千分比）。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>X 向坡度（千分比）。</returns>
        private int Calc_Slope_X(int vx, int vy)
        {
            if (_size_x == 0)
            {
                return 0;
            }
            if (vx == 0)
            {
                long d = (long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx, vy);
                return (int)(d * 1000 / _cell_size);
            }
            if (vx == _size_x)
            {
                long d = (long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx - 1, vy);
                return (int)(d * 1000 / _cell_size);
            }
            long dc = (long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx - 1, vy);
            return (int)(dc * 1000 / (2L * _cell_size));
        }

        /// <summary>
        /// 算一个格点的 Y 向坡度（千分比）。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>Y 向坡度（千分比）。</returns>
        private int Calc_Slope_Y(int vx, int vy)
        {
            if (_size_y == 0)
            {
                return 0;
            }
            if (vy == 0)
            {
                long d = (long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy);
                return (int)(d * 1000 / _cell_size);
            }
            if (vy == _size_y)
            {
                long d = (long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx, vy - 1);
                return (int)(d * 1000 / _cell_size);
            }
            long dc = (long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy - 1);
            return (int)(dc * 1000 / (2L * _cell_size));
        }

        /// <summary>
        /// 对坡度场做四顶点双线性插值。
        /// </summary>
        /// <param name="field">坡度场（长度 (Size_X + 1) × (Size_Y + 1)）。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="wx">X 内插权重（千分比）。</param>
        /// <param name="wy">Y 内插权重（千分比）。</param>
        /// <returns>插值结果。</returns>
        private long Bilinear_I(int[] field, int gx, int gy, long wx, long wy)
        {
            int stride = _size_x + 1;
            long v00 = field[gy * stride + gx];
            long v10 = field[gy * stride + gx + 1];
            long v01 = field[(gy + 1) * stride + gx];
            long v11 = field[(gy + 1) * stride + gx + 1];
            Int128 top = (Int128)v00 * (1000 - wx) + (Int128)v10 * wx;
            Int128 bottom = (Int128)v01 * (1000 - wx) + (Int128)v11 * wx;
            Int128 value = top * (1000 - wy) + bottom * wy;
            return (long)(value / 1000000);
        }

        /// <summary>
        /// 按编号取地形属性行。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>属性行；编号无效为 null。</returns>
        private Map_Terrain_Row? Find_Terrain(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrains.Length)
            {
                return null;
            }
            return _terrains[terrain_id - 1];
        }

        /// <summary>
        /// 解析一份地图文件内容——全量校验通过才返回地图实例。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="path">文件路径（仅用于出声）。</param>
        /// <param name="log">出声出口；可为 null（绑定前失败只记 `Last_Error`）。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>地图；失败为 null 并记 `Last_Error`。</returns>
        public static KRT_Map? Load(byte[] data, string path, I_Log? log, out string error)
        {
            KRT_Map parser = new KRT_Map(string.Empty, 1, 1, 1, new byte[1], new byte[1], new short[4], new Map_Terrain_Row[0], 0UL);
            parser._log = log;
            KRT_Map? loaded = parser.Parse(data, path);
            error = parser.Last_Error;
            return loaded;
        }

        /// <summary>
        /// 建立一份空地图的占位壳——测试与无地图装配使用。
        /// </summary>
        /// <param name="size_x">横向格数。</param>
        /// <param name="size_y">纵向格数。</param>
        /// <param name="cell_size">格距（千分位定点）。</param>
        /// <returns>全可通行、地形 1、高度全零的地图壳。</returns>
        public static KRT_Map Create_Empty(int size_x, int size_y, int cell_size)
        {
            Map_Terrain_Row row = new Map_Terrain_Row();
            row.Terrain_Key = "default";
            row.Atlas_Index = 0;
            row.Move_Cost = 1000;
            row.Buildable = true;
            byte[] pass = new byte[size_x * size_y * I_Map.Sub_Per_Cell * I_Map.Sub_Per_Cell / 4];
            byte[] terrain = new byte[((size_x + 1) / 2) * size_y];
            for (int i = 0; i < terrain.Length; i = i + 1)
            {
                terrain[i] = 0x11;
            }
            short[] height = new short[(size_x + 1) * (size_y + 1)];
            return new KRT_Map(string.Empty, size_x, size_y, cell_size, pass, terrain, height, new Map_Terrain_Row[] { row }, 0UL);
        }

        /// <summary>
        /// 解析实现——借用实例承载出声出口，解析成功时构造真正的实例返回。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>地图；失败为 null。</returns>
        private KRT_Map? Parse(byte[] data, string path)
        {
            ulong hash = Compute_Hash(data);
            int header_length;
            int body_start = Find_Binary_Body_Start(data, out header_length);
            if (body_start < 0)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 缺少二进制段标记 ｜ path=" + path);
                return null;
            }
            string header;
            try
            {
                header = Encoding.UTF8.GetString(data, 0, header_length);
            }
            catch (Exception ex)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 头部解码异常 ｜ path=" + path + " ｜ " + ex.Message);
                return null;
            }
            string protocol = string.Empty;
            string kind = string.Empty;
            string name = string.Empty;
            int size_x = 0;
            int size_y = 0;
            int cell_size = 0;
            System.Collections.Generic.List<Map_Terrain_Row> terrains = new System.Collections.Generic.List<Map_Terrain_Row>();
            string section = string.Empty;
            string[] lines = header.Split(Format_Keys.Line_End);
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string title;
                if (KRT_Text.Try_Parse_Title(line, out title) == true)
                {
                    section = title;
                    continue;
                }
                string key;
                string value;
                if (KRT_Text.Try_Split_Key_Value(line, out key, out value) == false)
                {
                    Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 行无键值分隔 ｜ path=" + path + " ｜ line=" + (i + 1));
                    return null;
                }
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                    }
                    if (string.Equals(key, Format_Keys.Kind_Key, StringComparison.Ordinal) == true)
                    {
                        kind = value;
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Map, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Name_Key, StringComparison.Ordinal) == true)
                    {
                        name = value;
                        continue;
                    }
                    if (string.Equals(key, Format_Keys.Size_X_Key, StringComparison.Ordinal) == true)
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out size_x) == false)
                        {
                            Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ Size_X 不可解析 ｜ path=" + path);
                            return null;
                        }
                        continue;
                    }
                    if (string.Equals(key, Format_Keys.Size_Y_Key, StringComparison.Ordinal) == true)
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out size_y) == false)
                        {
                            Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ Size_Y 不可解析 ｜ path=" + path);
                            return null;
                        }
                        continue;
                    }
                    if (string.Equals(key, Format_Keys.Cell_Size_Key, StringComparison.Ordinal) == true)
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out cell_size) == false)
                        {
                            Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ Cell_Size 不可解析 ｜ path=" + path);
                            return null;
                        }
                        continue;
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Terrain, StringComparison.Ordinal) == true)
                {
                    int terrain_id;
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out terrain_id) == false || terrain_id <= 0)
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形编号不可解析 ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    string[] cells = KRT_Text.Split_Values(value);
                    if (cells.Length != 4)
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形行应为四段（键|图集|代价|可建造）｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    if (terrain_id != (terrains.Count + 1))
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形编号必须从 1 连续 ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    if (cells[0].Length == 0)
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形键为空 ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    Map_Terrain_Row row = new Map_Terrain_Row();
                    row.Terrain_Key = cells[0];
                    if (int.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Atlas_Index) == false)
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 图集索引不可解析 ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    if (int.TryParse(cells[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Move_Cost) == false)
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 通行代价不可解析 ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    if (string.Equals(cells[3], "true", StringComparison.Ordinal) == true)
                    {
                        row.Buildable = true;
                    }
                    else if (string.Equals(cells[3], "false", StringComparison.Ordinal) == true)
                    {
                        row.Buildable = false;
                    }
                    else
                    {
                        Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 可建造标记应为 true/false ｜ path=" + path + " ｜ line=" + (i + 1));
                        return null;
                    }
                    terrains.Add(row);
                    continue;
                }
            }
            if (string.Equals(KRT_Text.Get_Major(protocol), KRT_Text.Get_Major(KRT_Text.Protocol_Text), StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 协议不兼容 ｜ path=" + path + " ｜ map=" + protocol + " ｜ current=" + KRT_Text.Protocol_Text);
                return null;
            }
            if (string.Equals(kind, Format_Keys.Kind_Map, StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ Kind 应为 Map ｜ path=" + path + " ｜ kind=" + kind);
                return null;
            }
            if (size_x <= 0 || size_y <= 0 || cell_size <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 尺寸或格距非法 ｜ path=" + path + " ｜ size=" + size_x + "x" + size_y + " ｜ cell=" + cell_size);
                return null;
            }
            if (terrains.Count <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 无地形段 ｜ path=" + path);
                return null;
            }
            if (terrains.Count > 15)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形种类超上限 15 ｜ path=" + path + " ｜ count=" + terrains.Count);
                return null;
            }
            int pass_stride = size_x;
            int terrain_stride = (size_x + 1) / 2;
            long pass_length = (long)pass_stride * size_y * I_Map.Sub_Per_Cell;
            long terrain_length = (long)terrain_stride * size_y;
            long height_count = (long)(size_x + 1) * (size_y + 1);
            long expected = pass_length + terrain_length + height_count * 2;
            long actual = data.LongLength - body_start;
            if (actual != expected)
            {
                Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 数据体长度不符 ｜ path=" + path + " ｜ 期望=" + expected + " 实际=" + actual);
                return null;
            }
            byte[] pass = new byte[pass_length];
            Array.Copy(data, body_start, pass, 0, pass_length);
            byte[] terrain = new byte[terrain_length];
            Array.Copy(data, body_start + pass_length, terrain, 0, terrain_length);
            short[] height = new short[height_count];
            int height_base = body_start + (int)pass_length + (int)terrain_length;
            for (int i = 0; i < height.Length; i = i + 1)
            {
                int offset = height_base + i * 2;
                int raw = data[offset] | (data[offset + 1] << 8);
                height[i] = (short)raw;
            }
            for (int i = 0; i < terrain.Length; i = i + 1)
            {
                int low = terrain[i] & 0x0F;
                int high = (terrain[i] >> 4) & 0x0F;
                if (low > terrains.Count)
                {
                    Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形编号越界 ｜ path=" + path + " ｜ terrain=" + low);
                    return null;
                }
                if (high > terrains.Count)
                {
                    Report(Log_Levels.Log_Level_Err, "地图加载失败 ｜ 地形编号越界 ｜ path=" + path + " ｜ terrain=" + high);
                    return null;
                }
            }
            Map_Terrain_Row[] terrain_rows = terrains.ToArray();
            return new KRT_Map(name, size_x, size_y, cell_size, pass, terrain, height, terrain_rows, hash);
        }

        /// <summary>
        /// 定位二进制数据体的起点。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="header_length">输出——头部文本字节长度（不含标记行）。</param>
        /// <returns>数据体起始偏移；未找到标记返回 −1。</returns>
        private static int Find_Binary_Body_Start(byte[] data, out int header_length)
        {
            header_length = 0;
            for (int i = 0; i + Binary_Tag_Length <= data.Length; i = i + 1)
            {
                if (i > 0 && data[i - 1] != 0x0A)
                {
                    continue;
                }
                if (Match_Tag(data, i) == false)
                {
                    continue;
                }
                int cursor = i + Binary_Tag_Length;
                if (cursor < data.Length && data[cursor] == 0x0D)
                {
                    cursor = cursor + 1;
                }
                if (cursor < data.Length && data[cursor] == 0x0A)
                {
                    header_length = i;
                    return cursor + 1;
                }
                if (cursor >= data.Length)
                {
                    header_length = i;
                    return cursor;
                }
            }
            return -1;
        }

        /// <summary>
        /// 比较 `#Binary` 标记字节序列。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="offset">起始偏移。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Match_Tag(byte[] data, int offset)
        {
            if (data[offset] != 0x23)
            {
                return false;
            }
            if (data[offset + 1] != 0x42)
            {
                return false;
            }
            if (data[offset + 2] != 0x69)
            {
                return false;
            }
            if (data[offset + 3] != 0x6E)
            {
                return false;
            }
            if (data[offset + 4] != 0x61)
            {
                return false;
            }
            if (data[offset + 5] != 0x72)
            {
                return false;
            }
            if (data[offset + 6] != 0x79)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 计算文件指纹——FNV-1a 64。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <returns>指纹值。</returns>
        private static ulong Compute_Hash(byte[] data)
        {
            ulong hash = Hash_Offset;
            for (int i = 0; i < data.Length; i = i + 1)
            {
                hash = hash ^ data[i];
                hash = hash * Hash_Prime;
            }
            return hash;
        }
    }
}
