using System;
using Keel_Main;
using Keel_Tree;

namespace TG_Game
{
    /// <summary>
    /// 开发人员信息模态——滚动展示项目详细，滚到底自行销毁。
    /// 滚动位置住数据区；窗口可见标志与滚动位置在自毁前复位，下次打开从头开始。
    /// 名单内容与可见段裁剪都住本类（游戏内容归逻辑层）；View 直接给出要显示的正文。
    /// </summary>
    public sealed class TG_Modal_Info : TG_Unit_Base, I_Modal_Unit
    {
        /// <summary>
        /// 每多少帧推进一行——12 行名单 / 窗口 4 行 / 上限 8 步，8 × 39 帧 ≈ 5 秒滚完全程。
        /// </summary>
        private const int Frames_Per_Line = 39;

        /// <summary>
        /// 开发人员信息名单——游戏内容，不进内核。
        /// </summary>
        private static readonly string[] Lines = new string[]
        {
            "Keel — 游戏运行期内核",
            "定位：与引擎无关的运行期机制框架",
            "结构：Keel 生态 / 宿主 / Godot 外观层 三实体分立",
            "内核：帧池 + 四类 Tick 单元 + 数据区 + 指令派发",
            "契约：Tree 零实现，Main 只对其落地",
            "确定性：同输入 + 同帧序 = 同结果",
            "数据：bool / int / long / string 四类定长块",
            "时间：逻辑 = 帧号 × 固定 16 ms",
            "输出：画面帧 = 全体单元 View 的拼接",
            "宿主：TG_View 选单演示",
            "版本：Tree / Main " + Read_Version(typeof(I_Core)) + " / " + Read_Version(typeof(K_Core)),
            "作者：雾理莎",
        };

        /// <summary>
        /// 内核入口——自毁时按实例号销毁自身（注入依赖）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 名单总行数（注入配置，不是演进状态）。
        /// </summary>
        private readonly int _total_lines;

        /// <summary>
        /// 窗口可见行数（注入配置）。
        /// </summary>
        private readonly int _visible_lines;



        /// <summary>
        /// 构造信息模态。
        /// </summary>
        /// <param name="core">内核入口；名单行数取编译期常量。</param>
        public TG_Modal_Info(I_Core core)
        {
            _core = core;
            _total_lines = TG_Data_Ids.Info_Total_Lines;
            _visible_lines = TG_Data_Ids.Info_Visible_Lines;
        }
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.modal.info";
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
                return "modal.info";
            }
        }

        /// <summary>
        /// 每帧推进滚动——到底即置不可见、归零并请求销毁自身。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            Span<bool> visible = span.Data.Get_Bool(TG_Data_Ids.Block_Window_Visible);
            Span<int> position = span.Data.Get_Int(TG_Data_Ids.Block_Scroll_Pos);
            Span<int> frames = span.Data.Get_Int(TG_Data_Ids.Block_Modal_Frames);
            visible[0] = true;

            frames[0] = frames[0] + 1;
            if (frames[0] < Frames_Per_Line)
            {
                return;
            }
            frames[0] = 0;

            int max_position = _total_lines - _visible_lines;
            if (max_position < 0)
            {
                max_position = 0;
            }
            position[0] = position[0] + 1;
            if (position[0] < max_position)
            {
                return;
            }
            // [段1] 滚到底——复位并请求销毁自身（帧末生效，下一帧不再 Tick）
            position[0] = 0;
            visible[0] = false;
            _core.Destroy(Unit_ID);
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#modal.info\nRole:开发人员信息\n";
        }

        /// <summary>
        /// 画面片段——给出滚动参数与当前可见正文（外部直接显示，不再自行裁切）。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            int position = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Scroll_Pos)[0];
            return "#modal.info\n滚动位置:" + position.ToString()
                + "\n可见行数:" + _visible_lines.ToString()
                + "\n总行数:" + _total_lines.ToString()
                + "\n正文:" + Build_Text(position) + "\n";
        }

        /// <summary>
        /// 取当前可见的一段名单——多值以「|」连接（外部按格式规范拆分）。
        /// 越界一律收敛，不抛异常。
        /// </summary>
        /// <param name="position">起始行。</param>
        /// <returns>可见正文。</returns>
        private string Build_Text(int position)
        {
            if (position < 0)
            {
                position = 0;
            }
            int visible = _visible_lines;
            if (visible <= 0)
            {
                visible = 1;
            }
            int end = position + visible;
            if (end > Lines.Length)
            {
                end = Lines.Length;
            }
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = position; i < end; i = i + 1)
            {
                if (i > position)
                {
                    builder.Append('|');
                }
                builder.Append(Lines[i]);
            }
            return builder.ToString();
        }

        /// <summary>
        /// 读取程序集版本的主次三段——读不到返回「未知」。
        /// </summary>
        /// <param name="type">目标类型（取其所在程序集）。</param>
        /// <returns>版本串（如 0.15.0）。</returns>
        private static string Read_Version(Type type)
        {
            Version? version = type.Assembly.GetName().Version;
            if (version == null)
            {
                return "未知";
            }
            return version.ToString(3);
        }
    }
}
