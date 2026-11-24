namespace Keel_Tree
{
    /// <summary>
    /// Tick 单元句柄——注册时返回，注销按句柄。
    /// </summary>
    public readonly struct Tick_Handle
    {
        /// <summary>
        /// 句柄编号：0 = 无效，1.. 由内核按注册顺序单调递增分配。
        /// </summary>
        private readonly int _handle_id;

        /// <summary>
        /// 以句柄编号构造。
        /// </summary>
        /// <param name="handle_id">句柄编号；0 表示无效句柄。</param>
        public Tick_Handle(int handle_id)
        {
            _handle_id = handle_id;
        }

        /// <summary>
        /// 无效句柄（编号 0）。
        /// </summary>
        public static Tick_Handle None
        {
            get
            {
                return new Tick_Handle(0);
            }
        }

        /// <summary>
        /// 句柄编号。
        /// </summary>
        public int Handle_Id
        {
            get
            {
                return _handle_id;
            }
        }
    }
}
