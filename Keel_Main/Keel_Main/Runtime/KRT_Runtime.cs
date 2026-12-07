using System;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 运行环境——进程级服务宿主（<see cref="I_Runtime"/> 实现）。宿主拉起、与宿主同寿。
    /// 职责：会话工厂 · 文件 IO 的实现持有 · 数据集加载与查询（进程级共享）· 地图装载（进程级共享）。
    /// </summary>
    public sealed class KRT_Runtime : I_Runtime
    {
        /// <summary>
        /// 文件 IO——各会话共享同一实现（IO 单点）。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 会话默认是否接入观测网络。
        /// </summary>
        private readonly bool _observation;

        /// <summary>
        /// 数据集——进程级共享，多包叠加；日志出口在会话建立后绑定。
        /// </summary>
        private readonly KRT_Data_Set _data_set;

        /// <summary>
        /// 地图——进程级共享的静态底图；宿主启动时装载一次，未装载时为空图（尺寸 0）。
        /// </summary>
        private KRT_Map _map;

        /// <summary>
        /// 最近一次地图加载的失败原因——成功时为空串。
        /// </summary>
        private string _map_error;

        /// <summary>
        /// 构造运行环境——取真实文件 IO。
        /// </summary>
        /// <param name="observation">会话默认是否接入观测网络。</param>
        public KRT_Runtime(bool observation) : this(new KRT_File_IO(), observation)
        {
        }

        /// <summary>
        /// 构造运行环境（IO 注入版）——测试用：注入内存替身后不写真实用户目录。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="observation">会话默认是否接入观测网络。</param>
        public KRT_Runtime(I_File_IO file_io, bool observation)
        {
            _file_io = file_io;
            _observation = observation;
            _data_set = new KRT_Data_Set(file_io, null);
            _map = KRT_Map.Create_Empty(0, 0, 1);
            _map_error = string.Empty;
        }

        /// <summary>
        /// 开一个会话——每内核实例一个；宿主在构造内核前调用。
        /// 关闭会话 = 对会话调用 <c>Dispose()</c>。
        /// </summary>
        /// <returns>会话。</returns>
        public I_Session Open_Session()
        {
            KRT_Session session = new KRT_Session(_file_io, _observation, _data_set, _map);
            _data_set.Bind_Log(session.Log);
            _map.Bind_Log(session.Log);
            return session;
        }

        /// <summary>
        /// 加载一个数据集文件——可多次调用实现多包叠加；后加载的包覆盖先包同名项（冲突出声）。
        /// 校验失败即整包不加载；失败原因见 <see cref="KRT_Data_Set.Last_Error"/> 与日志。
        /// </summary>
        /// <param name="path">数据集文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        public bool Load_Data_Set(string path)
        {
            return _data_set.Load(path);
        }

        /// <summary>
        /// 数据集查询面——始终可用（未加载任何包时为空集）。
        /// </summary>
        public I_Data_Set Data_Set
        {
            get
            {
                return _data_set;
            }
        }

        /// <summary>
        /// 加载一张地图——宿主启动时调用；再次调用替换当前地图，失败时保留原图。
        /// 校验失败即出声并记 `Map_Last_Error`。
        /// </summary>
        /// <param name="path">地图文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        public bool Load_Map(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                _map_error = "地图加载失败 ｜ 路径为空";
                return false;
            }
            if (_file_io.Exists(path) == false)
            {
                _map_error = "地图加载失败 ｜ 文件不存在 ｜ path=" + path;
                return false;
            }
            byte[] data;
            try
            {
                data = _file_io.Read_Bytes(path);
            }
            catch (Exception ex)
            {
                _map_error = "地图加载失败 ｜ 读取异常 ｜ path=" + path + " ｜ " + ex.Message;
                return false;
            }
            string error;
            KRT_Map? loaded = KRT_Map.Load(data, path, null, out error);
            if (loaded == null)
            {
                _map_error = error;
                return false;
            }
            _map = loaded;
            _map_error = string.Empty;
            return true;
        }

        /// <summary>
        /// 地图查询面——始终可用（未加载时为空图）。
        /// </summary>
        public I_Map Map
        {
            get
            {
                return _map;
            }
        }

        /// <summary>
        /// 最近一次地图加载的失败原因。
        /// </summary>
        public string Map_Last_Error
        {
            get
            {
                return _map_error;
            }
        }
    }
}
