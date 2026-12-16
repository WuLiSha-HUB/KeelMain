using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 窗口注册表——无限窗口的唯一入口：同键单例 · 前置 · 关闭隐藏 · 位置落盘（口径 → docs/editor-ui.md §四）。
    /// 窗口壳由 EDG_Window.tscn 实例化，挂在注册表节点下；壳内容由规格驱动，注册表不另造控件族。
    /// </summary>
    public partial class EDG_Window_Registry : Node
    {
        /// <summary>
        /// 窗口场景路径——壳形态的唯一来源。
        /// </summary>
        private const string Window_Scene_Path = "res://scenes/EDG_Window.tscn";

        /// <summary>
        /// 已打开的窗口——按窗口键索引；关闭只是隐藏，条目不删。
        /// </summary>
        private readonly Dictionary<string, EDG_Window> _windows = new Dictionary<string, EDG_Window>(StringComparer.Ordinal);

        /// <summary>
        /// 编辑器配置——位置尺寸读写面；未注入时不落盘。
        /// </summary>
        private ED_Editor_Config? _config;

        /// <summary>
        /// 文件 IO 服务——配置落盘经它。
        /// </summary>
        private I_File_IO? _io;

        /// <summary>
        /// 窗口场景——进入场景树时加载一次。
        /// </summary>
        private PackedScene? _window_scene;

        /// <summary>
        /// 进入场景树——加载窗口场景（失败即出声）。
        /// </summary>
        public override void _Ready()
        {
            _window_scene = GD.Load<PackedScene>(Window_Scene_Path);
            if (_window_scene == null)
            {
                GD.PushError("窗口注册表 ｜ 窗口场景加载失败 ｜ " + Window_Scene_Path);
            }
        }

        /// <summary>
        /// 注入配置与文件 IO——位置尺寸的读与写都经它们。
        /// </summary>
        /// <param name="config">编辑器配置。</param>
        /// <param name="io">文件 IO 服务。</param>
        public void Configure(ED_Editor_Config config, I_File_IO io)
        {
            _config = config;
            _io = io;
        }

        /// <summary>
        /// 打开窗口——同键存在即前置（不重建、不重置内容）；不存在即实例化壳并按规格装配。
        /// 位置尺寸取配置记录（越界钳回屏内），无记录取规格初值。
        /// </summary>
        /// <param name="spec">窗口规格。</param>
        /// <returns>窗口实例；键为空或场景缺失时返回 null。</returns>
        public EDG_Window? Open_Window(ED_Window_Spec spec)
        {
            if (string.IsNullOrEmpty(spec.Key) == true)
            {
                GD.PushWarning("窗口注册表 ｜ 窗口键为空 ｜ 拒绝打开");
                return null;
            }
            EDG_Window? existing;
            if (_windows.TryGetValue(spec.Key, out existing) == true)
            {
                existing.Show();
                existing.GrabFocus();
                return existing;
            }
            PackedScene? scene = _window_scene;
            if (scene == null)
            {
                GD.PushWarning("窗口注册表 ｜ 窗口场景未就绪 ｜ " + Window_Scene_Path);
                return null;
            }
            EDG_Window window = scene.Instantiate<EDG_Window>();
            window.Visible = false;
            AddChild(window);
            window.Bind_Spec(spec);
            // [段1] 位置——配置优先，越界钳回屏内并出声
            ED_Window_Rect rect = window.Get_Window_Rect();
            if (_config != null)
            {
                ED_Window_Rect saved;
                if (_config.Try_Get_Window_Rect(spec.Key, out saved) == true)
                {
                    rect = saved;
                }
            }
            Apply_Rect(window, rect, spec.Key);
            // [段2] 接线 + 入表 + 显示 + 落盘
            window.Rect_Changed += On_Window_Rect_Changed;
            window.Close_Requested += On_Window_Close_Requested;
            _windows.Add(spec.Key, window);
            window.Show();
            Save_Window_Rect(spec.Key, window.Get_Window_Rect());
            return window;
        }

        /// <summary>
        /// 重传窗口条目——壳不重建（内容更新的唯一入口）。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <param name="items">条目列表。</param>
        /// <returns>窗口存在并已更新返回 true。</returns>
        public bool Update_Window_Items(string key, ED_Window_Item[] items)
        {
            EDG_Window? window = Get_Window(key);
            if (window == null)
            {
                GD.PushWarning("窗口注册表 ｜ 更新内容找不到窗口 ｜ " + key);
                return false;
            }
            window.Set_Items(items);
            return true;
        }

        /// <summary>
        /// 关闭窗口——隐藏不销毁（保尺寸位置与内容）；不存在的键即无操作。
        /// </summary>
        /// <param name="key">窗口键。</param>
        public void Close_Window(string key)
        {
            EDG_Window? window = Get_Window(key);
            if (window == null)
            {
                return;
            }
            window.Hide();
            Save_Window_Rect(key, window.Get_Window_Rect());
        }

        /// <summary>
        /// 清空全部窗口——释放窗口壳并清空表（重载数据集时窗口面随新工作区全量重启）。
        /// </summary>
        public void Clear_Windows()
        {
            int count = _windows.Count;
            foreach (KeyValuePair<string, EDG_Window> pair in _windows)
            {
                pair.Value.QueueFree();
            }
            _windows.Clear();
            GD.Print("窗口注册表 ｜ 清空窗口 " + count);
        }

        /// <summary>
        /// 窗口是否已创建（含已隐藏）。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <returns>存在返回 true。</returns>
        public bool Has_Window(string key)
        {
            return _windows.ContainsKey(key);
        }

        /// <summary>
        /// 按窗口键取窗口实例。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <returns>窗口实例；未命中为 null。</returns>
        public EDG_Window? Get_Window(string key)
        {
            EDG_Window? window;
            if (_windows.TryGetValue(key, out window) == false)
            {
                return null;
            }
            return window;
        }

        /// <summary>
        /// 已创建窗口数——「条数一致」判据读它。
        /// </summary>
        /// <returns>窗口条数。</returns>
        public int Get_Window_Count()
        {
            return _windows.Count;
        }

        /// <summary>
        /// 落位置尺寸——屏幕可用区钳制（越界出声），再写给窗口。
        /// </summary>
        /// <param name="window">窗口。</param>
        /// <param name="rect">目标位置尺寸。</param>
        /// <param name="key">窗口键（出声用）。</param>
        private void Apply_Rect(EDG_Window window, ED_Window_Rect rect, string key)
        {
            Rect2I usable = DisplayServer.ScreenGetUsableRect();
            bool clamped = ED_Editor_Config.Clamp_Rect(ref rect, usable.Size.X, usable.Size.Y);
            if (clamped == true)
            {
                GD.PushWarning("窗口注册表 ｜ 位置越界已钳回屏内 ｜ " + key);
                EDG_Log.Add(EDG_Log.Level_Warn, "窗口位置越界已钳回屏内 ｜ " + key);
            }
            window.Set_Window_Rect(rect);
        }

        /// <summary>
        /// 记一个窗口的位置尺寸并落盘——打开 / 移动 / 关闭三处走同一条出口。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <param name="rect">位置尺寸。</param>
        private void Save_Window_Rect(string key, ED_Window_Rect rect)
        {
            if (_config == null || _io == null)
            {
                return;
            }
            _config.Set_Window_Rect(key, rect);
            _config.Save(_io);
            if (_config.Last_Error.Length > 0)
            {
                GD.PushWarning("窗口注册表 ｜ " + _config.Last_Error);
                EDG_Log.Add(EDG_Log.Level_Warn, _config.Last_Error);
            }
        }

        /// <summary>
        /// 窗口报位置尺寸变化——记入配置并落盘。
        /// </summary>
        /// <param name="key">窗口键。</param>
        private void On_Window_Rect_Changed(string key)
        {
            EDG_Window? window = Get_Window(key);
            if (window == null)
            {
                return;
            }
            Save_Window_Rect(key, window.Get_Window_Rect());
        }

        /// <summary>
        /// 窗口报关闭（壳已隐藏）——记入配置并落盘，实例保留在表内。
        /// </summary>
        /// <param name="key">窗口键。</param>
        private void On_Window_Close_Requested(string key)
        {
            EDG_Window? window = Get_Window(key);
            if (window == null)
            {
                return;
            }
            Save_Window_Rect(key, window.Get_Window_Rect());
        }
    }
}
