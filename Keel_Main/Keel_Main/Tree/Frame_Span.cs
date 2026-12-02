namespace Keel_Main
{
    /// <summary>
    /// 单帧 Tick 入参——帧号 + 步长 + 本帧指令集 + 数据区入口 + 随机源。
    /// readonly ref struct：编译期禁止存进字段，即「Unit 无状态」的类型约束。
    /// </summary>
    public readonly ref struct Frame_Span
    {
        /// <summary>
        /// 本帧的事实帧号。
        /// </summary>
        private readonly int _frame_index;

        /// <summary>
        /// 本帧逻辑步长（毫秒）——按毫秒倒计时的系统依赖它，不得自行假设。
        /// </summary>
        private readonly int _step_ms;

        /// <summary>
        /// 本帧指令集。
        /// </summary>
        private readonly Frame_Row _row;

        /// <summary>
        /// 数据区入口。
        /// </summary>
        private readonly I_Data_Space _data;

        /// <summary>
        /// 随机源。
        /// </summary>
        private readonly I_Random _random;

        /// <summary>
        /// 构造一帧的 Tick 入参。
        /// </summary>
        /// <param name="frame_index">本帧的事实帧号（内核游标取值，起点 0）。</param>
        /// <param name="step_ms">本帧逻辑步长（毫秒）。</param>
        /// <param name="row">本帧指令集。</param>
        /// <param name="data">数据区入口——Unit 取数的唯一来源。</param>
        /// <param name="random">随机源——Unit 取随机数的唯一通道。</param>
        public Frame_Span(int frame_index, int step_ms, Frame_Row row, I_Data_Space data, I_Random random)
        {
            _frame_index = frame_index;
            _step_ms = step_ms;
            _row = row;
            _data = data;
            _random = random;
        }

        /// <summary>
        /// 本帧的事实帧号。
        /// </summary>
        public int Frame_Index
        {
            get
            {
                return _frame_index;
            }
        }

        /// <summary>
        /// 本帧逻辑步长（毫秒）。
        /// </summary>
        public int Step_Ms
        {
            get
            {
                return _step_ms;
            }
        }

        /// <summary>
        /// 本帧指令集。
        /// </summary>
        public Frame_Row Row
        {
            get
            {
                return _row;
            }
        }

        /// <summary>
        /// 数据区入口。
        /// </summary>
        public I_Data_Space Data
        {
            get
            {
                return _data;
            }
        }

        /// <summary>
        /// 随机源——状态住在数据区，随整区打包搬移。
        /// </summary>
        public I_Random Random
        {
            get
            {
                return _random;
            }
        }
    }
}
