using System;

namespace Keel_Console
{
    /// <summary>
    /// 指令寄存行——`#Commands` 段的一个条目：指令码 / 归属单元；系统段与指令号由指令码派生。
    /// </summary>
    internal struct KC_Command_Row
    {
        /// <summary>
        /// 指令码（`(系统段 &lt;&lt; 16) | 指令号` 的位编码）。
        /// </summary>
        public int Op;

        /// <summary>
        /// 归属单元的实例号。
        /// </summary>
        public int Unit_Id;

        /// <summary>
        /// 归属单元的名字。
        /// </summary>
        public string Name;

        /// <summary>
        /// 系统段——指令码算术右移 16 位（系统层为 -1）。
        /// </summary>
        public int System_Id
        {
            get
            {
                return Op >> 16;
            }
        }

        /// <summary>
        /// 段内指令号——指令码低 16 位。
        /// </summary>
        public int Command_Id
        {
            get
            {
                return Op & 0xFFFF;
            }
        }

        /// <summary>
        /// 指令码的规范文本——十六进制八位零填充（与内核日志同形）。
        /// </summary>
        public string Op_Text
        {
            get
            {
                return "0x" + Op.ToString("X8");
            }
        }
    }
}
