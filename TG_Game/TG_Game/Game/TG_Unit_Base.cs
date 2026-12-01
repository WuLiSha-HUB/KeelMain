using System;
using System.Collections.Generic;
using Keel_Tree;

namespace TG_Game
{
    /// <summary>
    /// 游戏本体单元基类——统一实现实例身份与指令面。
    /// 游戏本体 Unit 之间允许互相知道（非复用型），故共用一份基础实现。
    /// 默认不响应任何指令：要接指令的子类覆写 <see cref="Get_Command_Codes"/> 与 <see cref="Get_Command_Delegate"/>。
    /// </summary>
    public abstract class TG_Unit_Base : I_Tick_Unit
    {
        /// <summary>
        /// 实例号——内核创建路径写入一次。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入一次。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 单元名。
        /// </summary>
        public abstract string Unit_Name
        {
            get;
        }

        /// <summary>
        /// 实例号——0 表示尚未写入。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——0 表示尚未写入。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }
        /// <summary>
        /// 单元类型键——快照结构段与按 key 重建的唯一标识；与类型的 <c>Key</c> 常量同值。
        /// </summary>
        public abstract string Unit_Key
        {
            get;
        }

        /// <summary>
        /// 写入实例身份——内核创建路径专用；只允许写入一次，重复调用即抛异常。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0)
            {
                throw new InvalidOperationException("实例身份只允许写入一次：" + Unit_Name);
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本单元响应的指令码清单——默认空（不接指令）。
        /// </summary>
        /// <returns>指令码清单。</returns>
        public virtual IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——默认恒空。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        public virtual Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧动作。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public abstract void Tick(Frame_Span span);

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息串。</returns>
        public abstract string Get_Unit_Info();

        /// <summary>
        /// 画面片段。
        /// </summary>
        /// <returns>View 串。</returns>
        public abstract string Get_View();
    }
}
