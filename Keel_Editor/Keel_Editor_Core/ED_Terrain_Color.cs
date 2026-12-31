/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using System;
using System.IO;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 地形基色表——从每个地形的角形图集 PNG 取满铺片（mask = 15）的平均不透明色，作为该地形的「地形色」。
    /// 口径与编辑器 GUI 的地形贴图同源（`docs/art-asset-spec.md` §八 · 角形图集 4 × 4）；图集尺寸常量同 EDG_Terrain_Surface 复述。
    /// 未配贴图 / 图集尺寸不符 / 满铺片全透明 → 该地形计入缺失（不渲染该地形 · 出声）。
    /// </summary>
    public sealed class ED_Terrain_Color
    {
        /// <summary>
        /// 单片边长（像素）——同 EDG_Terrain_Surface.Tile_Px。
        /// </summary>
        public const int Tile_Px = 128;

        /// <summary>
        /// 角形图集每边片数（4 × 4 = 16 片）。
        /// </summary>
        public const int Atlas_Side = 4;

        /// <summary>
        /// 角形图集边长（像素）——4 × 128 = 512。
        /// </summary>
        public const int Atlas_Px = 512;

        /// <summary>
        /// 满铺片（四角全包）的掩码号——位于图集第 4 行第 4 列。
        /// </summary>
        private const int Full_Mask = 15;

        /// <summary>
        /// 不透明像素阈值——alpha 达到此值才计入平均色。
        /// </summary>
        private const byte Opaque_Alpha = 128;

        /// <summary>
        /// 每地形号的红分量（下标 = 地形号）。
        /// </summary>
        private readonly byte[] _red;

        /// <summary>
        /// 每地形号的绿分量。
        /// </summary>
        private readonly byte[] _green;

        /// <summary>
        /// 每地形号的蓝分量。
        /// </summary>
        private readonly byte[] _blue;

        /// <summary>
        /// 每地形号是否取到基色。
        /// </summary>
        private readonly bool[] _has;

        /// <summary>
        /// 未取到基色的地形数——缺图 / 尺寸不符 / 满铺片全透明各计一条。
        /// </summary>
        public int Missing_Count
        {
            get;
            private set;
        }

        /// <summary>
        /// 构造基色表——只由 <see cref="Build"/> 调用。
        /// </summary>
        /// <param name="terrain_count">地形种类数。</param>
        private ED_Terrain_Color(int terrain_count)
        {
            int size = terrain_count + 1;
            if (size < 1)
            {
                size = 1;
            }
            _red = new byte[size];
            _green = new byte[size];
            _blue = new byte[size];
            _has = new bool[size];
        }

        /// <summary>
        /// 按地图地形表逐个取图集基色——读 `assets_dir/terrain_&lt;地形键&gt;.png` 的满铺片平均不透明色。
        /// </summary>
        /// <param name="map">地图契约（地形表来源）。</param>
        /// <param name="assets_dir">地形图集目录。</param>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="error">诊断文本（缺失说明）；完全干净时为空串。</param>
        /// <returns>基色表（缺失的地形 `Try_Get` 返回 false）。</returns>
        public static ED_Terrain_Color Build(I_Map map, string assets_dir, I_File_IO io, out string error)
        {
            error = string.Empty;
            if (map == null)
            {
                error = "地形基色构建失败 ｜ 地图为空";
                return new ED_Terrain_Color(0);
            }
            ED_Terrain_Color colors = new ED_Terrain_Color(map.Terrain_Count);
            if (io == null)
            {
                error = "地形基色构建失败 ｜ 文件 IO 为空";
                return colors;
            }
            // [段1] 逐地形读图集
            for (int terrain_id = 1; terrain_id <= map.Terrain_Count; terrain_id = terrain_id + 1)
            {
                string key = map.Get_Terrain_Key(terrain_id);
                string missing = string.Empty;
                if (string.IsNullOrEmpty(key) == true)
                {
                    missing = "地形号 " + terrain_id + " 无地形键";
                }
                else if (string.IsNullOrEmpty(assets_dir) == true)
                {
                    missing = key + " 未定位地形图集目录";
                }
                else
                {
                    string path = Path.Combine(assets_dir, "terrain_" + key + ".png");
                    if (io.Exists(path) == false)
                    {
                        missing = key + " 缺图集文件";
                    }
                    else
                    {
                        byte[] data = new byte[0];
                        bool read_failed = false;
                        try
                        {
                            data = io.Read_Bytes(path);
                        }
                        catch (Exception ex)
                        {
                            read_failed = true;
                            missing = key + " 读图集失败 ｜ " + ex.GetType().Name;
                        }
                        if (read_failed == false)
                        {
                            byte red = 0;
                            byte green = 0;
                            byte blue = 0;
                            if (Sample_Full_Tile(data, out red, out green, out blue, out missing) == true)
                            {
                                colors._red[terrain_id] = red;
                                colors._green[terrain_id] = green;
                                colors._blue[terrain_id] = blue;
                                colors._has[terrain_id] = true;
                                continue;
                            }
                        }
                    }
                }
                colors.Missing_Count = colors.Missing_Count + 1;
                if (error.Length > 0)
                {
                    error = error + " ； ";
                }
                error = error + missing;
            }
            return colors;
        }

        /// <summary>
        /// 取地形基色。
        /// </summary>
        /// <param name="terrain_id">地形号（1 起）。</param>
        /// <param name="red">输出：红。</param>
        /// <param name="green">输出：绿。</param>
        /// <param name="blue">输出：蓝。</param>
        /// <returns>有基色返回 true。</returns>
        public bool Try_Get(int terrain_id, out byte red, out byte green, out byte blue)
        {
            red = 0;
            green = 0;
            blue = 0;
            if (terrain_id <= 0 || terrain_id >= _has.Length)
            {
                return false;
            }
            if (_has[terrain_id] == false)
            {
                return false;
            }
            red = _red[terrain_id];
            green = _green[terrain_id];
            blue = _blue[terrain_id];
            return true;
        }

        /// <summary>
        /// 从图集 PNG 字节取满铺片（mask = 15）的平均不透明色——先解码再按片区间采样。
        /// </summary>
        /// <param name="data">PNG 文件字节。</param>
        /// <param name="red">输出：平均红。</param>
        /// <param name="green">输出：平均绿。</param>
        /// <param name="blue">输出：平均蓝。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>取到非透明像素返回 true。</returns>
        private static bool Sample_Full_Tile(byte[] data, out byte red, out byte green, out byte blue, out string error)
        {
            red = 0;
            green = 0;
            blue = 0;
            error = string.Empty;
            int width = 0;
            int height = 0;
            byte[] rgba = new byte[0];
            if (ED_Png_Reader.Read(data, out width, out height, out rgba, out error) == false)
            {
                return false;
            }
            if (width != Atlas_Px || height != Atlas_Px)
            {
                error = "图集尺寸不符 ｜ 期望 " + Atlas_Px + "×" + Atlas_Px + " ｜ 实得 " + width + "×" + height;
                return false;
            }
            int row = Full_Mask / Atlas_Side;
            int col = Full_Mask % Atlas_Side;
            int start_x = col * Tile_Px;
            int start_y = row * Tile_Px;
            long sum_r = 0;
            long sum_g = 0;
            long sum_b = 0;
            long count = 0;
            for (int y = start_y; y < start_y + Tile_Px; y = y + 1)
            {
                for (int x = start_x; x < start_x + Tile_Px; x = x + 1)
                {
                    int offset = (y * width + x) * 4;
                    if (rgba[offset + 3] < Opaque_Alpha)
                    {
                        continue;
                    }
                    sum_r = sum_r + rgba[offset];
                    sum_g = sum_g + rgba[offset + 1];
                    sum_b = sum_b + rgba[offset + 2];
                    count = count + 1;
                }
            }
            if (count == 0)
            {
                error = "满铺片全透明";
                return false;
            }
            red = (byte)(sum_r / count);
            green = (byte)(sum_g / count);
            blue = (byte)(sum_b / count);
            return true;
        }
    }
}

*/
