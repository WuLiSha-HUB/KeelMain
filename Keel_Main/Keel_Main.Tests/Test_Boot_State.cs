using System;
using System.Collections.Generic;
using Keel_Tree;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 启动态替身——内核构造需要，只占位不做任何事。
    /// 测试项目共用（各测试类不再各写一份）。
    /// </summary>
    internal sealed class Test_Boot_State : I_Boot_State
    {
        /// <summary>
        /// 接收内核入口——替身忽略。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public void Set_Core(I_Core core)
        {
        }
        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "Boot";
            }
        }

        /// <summary>
        /// 实例号——替身不参与身份分配。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return 0;
            }
        }

        /// <summary>
        /// 类型号——替身不参与身份分配。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return 0;
            }
        }

        /// <summary>
        /// 接收身份——替身忽略。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
        }

        /// <summary>
        /// 声明的指令码——不接指令。
        /// </summary>
        /// <returns>空清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指令委托——不接指令。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为空。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧动作——空。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>一句话说明。</returns>
        public string Get_Unit_Info()
        {
            return "#Boot\nTotal:启动占位\n";
        }

        /// <summary>
        /// 外观层快照串。
        /// </summary>
        /// <returns>快照。</returns>
        public string Get_View()
        {
            return "#Boot\nCount:0\n";
        }
    }
}
