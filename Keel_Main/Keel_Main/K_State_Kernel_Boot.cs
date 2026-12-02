using System.Collections.Generic;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 内核内置启动态——启动链第一段：按装配清单创建系统与实体，再把首态交给第二段。
    /// 它不参与游戏世界推进，View 与 Info 均为空串；拉起下一段后即被替换出表。
    /// 清单来自启动参数，内核不认识成员概念——清单里既可以是通用系统，也可以是游戏本体。
    /// </summary>
    internal sealed class K_State_Kernel_Boot : I_State_Unit
    {
        /// <summary>
        /// 单元类型键——内置启动态的序列化名。
        /// </summary>
        public const string Key = "kernel.kernel_boot";

        /// <summary>
        /// 空指令码清单——启动态不响应任何指令。
        /// </summary>
        private static readonly List<int> No_Codes = new List<int>();

        /// <summary>
        /// 内核入口——创建系统与实体、拉起下一段首态。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 启动期创建的 cats 单元类型键清单——null 表示无。
        /// </summary>
        private readonly string[]? _cats_keys;

        /// <summary>
        /// 启动期创建的 dogs 单元类型键清单——null 表示无。
        /// </summary>
        private readonly string[]? _dogs_keys;

        /// <summary>
        /// 第二段首态的类型键。
        /// </summary>
        private readonly string _next_state_key;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造内置启动态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="cats_keys">cats 单元类型键清单；null 表示无。</param>
        /// <param name="dogs_keys">dogs 单元类型键清单；null 表示无。</param>
        /// <param name="next_state_key">第二段首态的类型键。</param>
        public K_State_Kernel_Boot(I_Core core, string[]? cats_keys, string[]? dogs_keys, string next_state_key)
        {
            _core = core;
            _cats_keys = cats_keys;
            _dogs_keys = dogs_keys;
            _next_state_key = next_state_key;
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "K_State_Kernel_Boot";
            }
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 实例号——创建后不变。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——创建后不变。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径调用；重复写入即拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0 || _type_id != 0)
            {
                return;
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本态响应的指令码清单——启动态不响应用户指令。
        /// </summary>
        /// <returns>空清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return No_Codes;
        }

        /// <summary>
        /// 取指定指令码的处理委托——启动态无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 启动帧 Tick——按清单创建单元，再拉起第二段首态；自身随后被替换出表。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            Create_Units(_cats_keys, true);
            Create_Units(_dogs_keys, false);
            I_State_Unit? next = _core.Create_State(_next_state_key);
            if (next == null)
            {
                _core.Log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "启动链第二段构造失败 ｜ key=" + _next_state_key);
            }
        }

        /// <summary>
        /// 单元信息串——启动态不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——启动态不参与画面帧聚合，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 按清单逐个创建单元——类别由调用方给定；创建失败由内核出声，此处不中断后续条目。
        /// </summary>
        /// <param name="keys">类型键清单；null 表示无。</param>
        /// <param name="cats">true 走 cats 创建口，false 走 dogs 创建口。</param>
        private void Create_Units(string[]? keys, bool cats)
        {
            if (keys == null)
            {
                return;
            }
            for (int i = 0; i < keys.Length; i = i + 1)
            {
                if (cats == true)
                {
                    _core.Create_Cats(keys[i]);
                }
                else
                {
                    _core.Create_Dogs(keys[i]);
                }
            }
        }
    }
}
