using System;
using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 测试项目列表态——宿主演示的第二个单层 state，与主菜单互切。
    /// 条目内容住在数据区（`Block_Test_Items`），View 只报条数；显示编排全归宿主。
    /// </summary>
    public sealed class Test_List_State : I_State_Unit
    {
        /// <summary>
        /// 数据区入口——注入依赖（结构引用），不是演进状态。
        /// </summary>
        private readonly I_Data_Space _data;

        /// <summary>
        /// 被 Tick 的帧数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 构造列表态。
        /// </summary>
        /// <param name="data">数据区入口。</param>
        public Test_List_State(I_Data_Space data)
        {
            _data = data;
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "state.test_list";
            }
        }

        /// <summary>
        /// 每帧推进——列表本身无业务逻辑。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            _ticks = _ticks + 1;
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public string Get_Unit_Info()
        {
            return "————state.test_list——————\nRole：测试项目列表\n";
        }

        /// <summary>
        /// 画面片段——报驻留帧数与已填条目数。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            ReadOnlySpan<string> items = _data.Get_Str_Read(Data_Ids.Block_Test_Items);
            int filled = 0;
            for (int i = 0; i < items.Length; i = i + 1)
            {
                if (string.IsNullOrEmpty(items[i]) == false)
                {
                    filled = filled + 1;
                }
            }
            return "————state.test_list——————\n阶段：Test_List\n驻留帧数：" + _ticks.ToString() + "\n条目数：" + filled.ToString() + "\n";
        }
    }
}
