namespace Keel_Tree
{
    /// <summary>
    /// 帧槽——单条指令。纯值结构体，不含引用字段。
    /// </summary>
    public struct Frame_Slot
    {
        /// <summary>
        /// 指令发出方：-1 = 内核 · 0 / 1 / 2 = 1 / 2 / 3 号玩家（上限见 Frame_Row.Player_Max）。
        /// </summary>
        public int Owner;

        /// <summary>
        /// 指令编码：(系统_ID &lt;&lt; 16) | 指令_ID——解码表见 docs/command-codes.md。
        /// </summary>
        public int Op;

        /// <summary>
        /// 第一个整型参数；本指令不使用该参数时写 0。
        /// </summary>
        public int Arg_1;

        /// <summary>
        /// 第二个整型参数；本指令不使用该参数时写 0。
        /// </summary>
        public int Arg_2;
    }
}
