using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 会话——内核对运行环境的唯一窗口（<see cref="I_Session"/> 实现）。
    /// 持运行目录 / 日志 / 帧落盘 / 观测模块 / 四类别注册表；内核构造时自注册（双向引用）。
    /// 生命周期长于内核：宿主开会话 → 构造内核 → 内核 Dispose（写终态快照）→ 会话 Dispose（收尾）。
    /// </summary>
    public sealed class KRT_Session : I_Session
    {
        /// <summary>
        /// 文件 IO——各服务共用同一实现。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 本次运行的目录管理。
        /// </summary>
        private readonly KRT_Run_Dir _run_dir;

        /// <summary>
        /// 日志模块——内核统一出声出口。
        /// </summary>
        private readonly KRT_Log _log;

        /// <summary>
        /// 帧落盘模块。
        /// </summary>
        private readonly KRT_Frame_Log _frame_log;

        /// <summary>
        /// 是否接入观测网络。
        /// </summary>
        private readonly bool _observation_enabled;

        /// <summary>
        /// 数据集——进程级共享；未由运行环境传入时本会话自建空集。
        /// </summary>
        private readonly I_Data_Set _data_set;

        /// <summary>
        /// 地图——进程级共享；未由运行环境传入时本会话自建空图（尺寸 0）。
        /// </summary>
        private readonly I_Map _map;

        /// <summary>
        /// cats 注册表。
        /// </summary>
        private readonly KRT_Registry _reg_cats;

        /// <summary>
        /// dogs 注册表。
        /// </summary>
        private readonly KRT_Registry _reg_dogs;

        /// <summary>
        /// state 注册表。
        /// </summary>
        private readonly KRT_Registry _reg_state;

        /// <summary>
        /// modal 注册表。
        /// </summary>
        private readonly KRT_Registry _reg_modal;

        /// <summary>
        /// 观测模块——接入关或内核未注册时为 null。
        /// </summary>
        private KRT_Observation? _observation;

        /// <summary>
        /// 所属内核——内核构造期自注册写入；帧末信号与观测取数都经它。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 当前正在执行的帧号——内核置入，日志条目据此填帧号槽位；帧外为 null。
        /// </summary>
        private int? _log_frame;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造会话——建运行目录、日志、帧落盘与四类别注册表。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="observation">是否接入观测网络。</param>
        /// <param name="data_set">数据集（进程级共享）；为 null 时本会话自建空集。</param>
        /// <param name="map">地图（进程级共享）；为 null 时本会话自建空图。</param>
        public KRT_Session(I_File_IO file_io, bool observation, I_Data_Set? data_set = null, I_Map? map = null)
        {
            _file_io = file_io;
            _observation_enabled = observation;
            _run_dir = new KRT_Run_Dir(file_io, observation);
            _log = new KRT_Log(file_io, observation, _run_dir.Run_Dir_Path, Get_Log_Frame);
            file_io.Set_Log(_log);
            if (data_set == null)
            {
                _data_set = new KRT_Data_Set(file_io, _log);
            }
            else
            {
                _data_set = data_set;
                KRT_Data_Set? concrete = data_set as KRT_Data_Set;
                if (concrete != null)
                {
                    concrete.Bind_Log(_log);
                }
            }
            if (map == null)
            {
                _map = KRT_Map.Create_Empty(0, 0, 1);
            }
            else
            {
                _map = map;
            }
            _frame_log = new KRT_Frame_Log(file_io, _log, observation, _run_dir.Run_Dir_Path);
            _reg_cats = new KRT_Registry(_log, "cats");
            _reg_dogs = new KRT_Registry(_log, "dogs");
            _reg_state = new KRT_Registry(_log, "state");
            _reg_modal = new KRT_Registry(_log, "modal");
            _observation = null;
            _core = null;
            _log_frame = null;
            _disposed = false;
            Report_Run_Dir();
        }

        /// <summary>
        /// 运行目录绝对路径——本次运行的产物根。
        /// </summary>
        public string Run_Dir_Path
        {
            get
            {
                return _run_dir.Run_Dir_Path;
            }
        }

        /// <summary>
        /// 观测模块——接入关或内核未注册时为 null（宿主与测试可读）。
        /// </summary>
        public KRT_Observation? Observation
        {
            get
            {
                return _observation;
            }
        }

        /// <summary>
        /// 登记 cats 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <param name="factory">构造配方。</param>
        public void Register_Cats(string key, Unit_Factory factory)
        {
            _reg_cats.Add(key, factory);
        }

        /// <summary>
        /// 登记 dogs 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <param name="factory">构造配方。</param>
        public void Register_Dogs(string key, Unit_Factory factory)
        {
            _reg_dogs.Add(key, factory);
        }

        /// <summary>
        /// 登记 state 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <param name="factory">构造配方。</param>
        public void Register_State(string key, Unit_Factory factory)
        {
            _reg_state.Add(key, factory);
        }

        /// <summary>
        /// 登记 modal 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <param name="factory">构造配方。</param>
        public void Register_Modal(string key, Unit_Factory factory)
        {
            _reg_modal.Add(key, factory);
        }

        /// <summary>
        /// 数据集查询面——进程级共享，未加载任何包时为空集。
        /// </summary>
        public I_Data_Set Data_Set
        {
            get
            {
                return _data_set;
            }
        }

        /// <summary>
        /// 地图查询面——进程级共享，未装载时为空图（尺寸 0）。
        /// </summary>
        public I_Map Map
        {
            get
            {
                return _map;
            }
        }

        /// <summary>
        /// 内核统一出声出口。
        /// </summary>
        public I_Log Log
        {
            get
            {
                return _log;
            }
        }

        /// <summary>
        /// 本会话是否接入观测网络。
        /// </summary>
        public bool Observation_Enabled
        {
            get
            {
                return _observation_enabled;
            }
        }

        /// <summary>
        /// 注册内核实例——内核构造期调用一次；会话据此建观测模块并持内核引用（双向引用）。
        /// </summary>
        /// <param name="core">内核实例。</param>
        public void Register_Core(I_Core core)
        {
            if (_disposed == true)
            {
                return;
            }
            _core = core;
            // 观测模块恒建——未接入时 Enabled=false，行为等同「零观测开销」；调用方据此判断而非判空
            KRT_Observation observation = new KRT_Observation(core, _log, _file_io, _observation_enabled);
            _observation = observation;
            observation.Start();
        }

        /// <summary>
        /// 置当前正在执行的帧号——内核帧内调用；帧外传 null。
        /// </summary>
        /// <param name="frame_index">事实帧号；帧外为 null。</param>
        public void Set_Log_Frame(int? frame_index)
        {
            _log_frame = frame_index;
        }

        /// <summary>
        /// 帧末信号——内核每帧末调用一次；会话转分发到观测面。
        /// </summary>
        public void On_Frame_End()
        {
            KRT_Observation? observation = _observation;
            if (observation != null)
            {
                observation.On_Frame_End();
            }
        }

        /// <summary>
        /// 提交一帧到帧落盘——接入关时为空操作。
        /// </summary>
        /// <param name="frame_index">事实帧号。</param>
        /// <param name="row">帧内容。</param>
        public void Append_Frame(int frame_index, Frame_Row row)
        {
            _frame_log.Append(frame_index, row);
        }

        /// <summary>
        /// 写录像头——启动参数与结构常量，只写一次。
        /// </summary>
        /// <param name="seed">实际使用的随机数种子。</param>
        /// <param name="step_ms">逻辑步长（毫秒）。</param>
        /// <param name="pool_watermark">内存保留上限帧数。</param>
        /// <param name="pool_reclaim_count">单次回收帧数。</param>
        public void Write_Frame_Head(string seed, int step_ms, int pool_watermark, int pool_reclaim_count)
        {
            _frame_log.Write_Head_Once(seed, step_ms, pool_watermark, pool_reclaim_count);
        }

        /// <summary>
        /// 写一份状态快照——帧号 + 单元结构段 + 数据区整区文本。
        /// </summary>
        /// <param name="frame_index">取快照时的帧号。</param>
        /// <param name="units_text">单元结构段全文（含 `#Units` 标题行）。</param>
        /// <param name="pack_text">数据区整区文本。</param>
        public void Write_Snapshot(int frame_index, string units_text, string pack_text)
        {
            _frame_log.Write_Snapshot(frame_index, units_text, pack_text);
        }

        /// <summary>
        /// 按 key 查 cats 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>配方；未登记为 null。</returns>
        public Unit_Factory? Find_Cats(string key)
        {
            return _reg_cats.Find(key);
        }

        /// <summary>
        /// 按 key 查 dogs 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>配方；未登记为 null。</returns>
        public Unit_Factory? Find_Dogs(string key)
        {
            return _reg_dogs.Find(key);
        }

        /// <summary>
        /// 按 key 查 state 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>配方；未登记为 null。</returns>
        public Unit_Factory? Find_State(string key)
        {
            return _reg_state.Find(key);
        }

        /// <summary>
        /// 按 key 查 modal 单元的构造配方。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>配方；未登记为 null。</returns>
        public Unit_Factory? Find_Modal(string key)
        {
            return _reg_modal.Find(key);
        }

        /// <summary>
        /// 关闭会话——停观测、收帧落盘与日志；内核应已先自行 Dispose。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            KRT_Observation? observation = _observation;
            if (observation != null)
            {
                observation.Dispose();
                _observation = null;
            }
            _frame_log.Dispose();
            _log.Dispose();
            _core = null;
        }

        /// <summary>
        /// 取当前正在执行的帧号——日志模块写条目时回调；帧外返回 null。
        /// </summary>
        /// <returns>帧号；帧外为 null。</returns>
        private int? Get_Log_Frame()
        {
            return _log_frame;
        }

        /// <summary>
        /// 出声运行目录的索引与清理结果——清理是常态机制，只报一次汇总。
        /// </summary>
        private void Report_Run_Dir()
        {
            if (_run_dir.Error.Length > 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "KRT_Session", "运行目录 ｜ " + _run_dir.Error);
            }
            if (_run_dir.Clean_Deleted_Count > 0 || _run_dir.Clean_Skipped_Count > 0)
            {
                int level = Log_Levels.Log_Level_Info;
                if (_run_dir.Clean_Skipped_Count > 0)
                {
                    level = Log_Levels.Log_Level_Warn;
                }
                _log.Log_Write(level, "KRT_Session", "清理运行目录 ｜ 删除=" + _run_dir.Clean_Deleted_Count.ToString() + " ｜ 跳过=" + _run_dir.Clean_Skipped_Count.ToString());
            }
        }
    }
}
