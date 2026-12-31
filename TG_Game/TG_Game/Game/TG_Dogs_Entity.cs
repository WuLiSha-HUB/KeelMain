using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 实体壳——实体服务按模板的单元类型键键控创建的占位单元（Dogs · 键 tg.dogs.entity）。
    /// 3D ACT 测试态只借它承载实体身份（Unit_ID）；自身无行为、不接指令、View 为空串。
    /// </summary>
    public sealed class TG_Dogs_Entity : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.entity";

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public override string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "dogs.entity";
            }
        }

        /// <summary>
        /// 每帧动作——实体壳无行为（空转）。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
        }

        /// <summary>
        /// 单元信息串——实体壳不参与观测输出。
        /// </summary>
        /// <returns>空串。</returns>
        public override string Get_Unit_Info()
        {
            return "";
        }

        /// <summary>
        /// 画面片段——表现归游戏本体与外观层。
        /// </summary>
        /// <returns>空串。</returns>
        public override string Get_View()
        {
            return "";
        }
    }
}
