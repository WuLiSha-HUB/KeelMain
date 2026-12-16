using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 状态栏（K65）——装载成功后的自证：包名 / 协议 / 类型数 / 装饰物实例数 / 地图指纹。
    /// 数值一律取自工作区的 Runtime 装载面（`I_Map` / `I_Entity_Set` / `I_Deco_Set`），
    /// 不做二次计算；指纹是地图文件全内容的 FNV-1a 累积串，与内容同源。
    /// E3 起可再与快照头 `Map_Hash` 对照，E1 无内核，不假造那一栏。
    /// </summary>
    public partial class EDG_Region_Status : EDG_Region
    {
        /// <summary>
        /// 包名槽。
        /// </summary>
        private Label _pack = null!;

        /// <summary>
        /// 协议槽。
        /// </summary>
        private Label _protocol = null!;

        /// <summary>
        /// 类型数槽。
        /// </summary>
        private Label _types = null!;

        /// <summary>
        /// 装饰物实例数槽。
        /// </summary>
        private Label _instances = null!;

        /// <summary>
        /// 地图指纹槽。
        /// </summary>
        private Label _hash = null!;

        /// <summary>
        /// 底栏错误位——装载失败一类硬错误的可见出口（Log 页未激活时仍可见）。
        /// </summary>
        private Label _error = null!;

        /// <summary>
        /// 错误位当前文本（空 = 无错误）。
        /// </summary>
        private string _error_text = string.Empty;

        /// <summary>
        /// 五段文本拼成的一行——冒烟按这一份断言，界面按槽分布显示。
        /// </summary>
        private string _line = string.Empty;

        /// <summary>
        /// 进入场景树：取五个槽位节点（tscn 预置）。
        /// </summary>
        public override void _Ready()
        {
            _pack = GetNode<Label>("Status_Box/EDG_Status_Pack");
            _protocol = GetNode<Label>("Status_Box/EDG_Status_Protocol");
            _types = GetNode<Label>("Status_Box/EDG_Status_Types");
            _instances = GetNode<Label>("Status_Box/EDG_Status_Instances");
            _hash = GetNode<Label>("Status_Box/EDG_Status_Hash");
            _error = GetNode<Label>("Status_Box/EDG_Status_Error");
        }

        /// <summary>
        /// 按工作区刷新五个槽位——数一律 Runtime 直读。
        /// </summary>
        public override void Refresh()
        {
            ED_Workspace? workspace = Workspace;
            if (workspace == null)
            {
                GD.PushWarning("状态栏未绑定工作区");
                return;
            }
            ED_Edit_Model? model = Model;
            if (model == null)
            {
                GD.PushWarning("状态栏未绑定编辑模型");
                return;
            }
            I_Map map = workspace.Runtime.Map;
            string pack = "包 " + map.Name;
            string protocol = "协议 " + KRT_Text.Protocol_Text;
            string types = "类型 " + model.Type_Count;
            string instances = "装饰物实例 " + model.Instance_Count;
            string hash = "地图指纹 " + map.Hash;
            _pack.Text = pack;
            _protocol.Text = protocol;
            _types.Text = types;
            _instances.Text = instances;
            _hash.Text = hash;
            _line = pack + " · " + protocol + " · " + types + " · " + instances + " · " + hash;
        }

        /// <summary>
        /// 写底栏错误位——空串表示无错误；非空即显示（装载失败一类硬错误）。
        /// </summary>
        /// <param name="text">错误文本（空 = 清空）。</param>
        public void Set_Error(string text)
        {
            _error_text = text;
            _error.Text = text;
        }

        /// <summary>
        /// 读底栏错误位当前文本——冒烟断言用。
        /// </summary>
        /// <returns>错误文本（空 = 无错误）。</returns>
        public string Get_Error()
        {
            return _error_text;
        }

        /// <summary>
        /// 当前状态栏文本——冒烟断言用（读的是界面上真正显示的那份）。
        /// </summary>
        /// <returns>五段拼接的一行。</returns>
        public string Get_Status_Line()
        {
            return _line;
        }
    }
}
