using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 窗口注册表——无限窗口的唯一入口：同键单例 · 前置 · 关闭隐藏 · 弹出位置取鼠标点（口径 → docs/editor-ui.md §四）。
    /// 窗口壳由 EDG_Window.tscn 实例化，挂在注册表节点下；壳内容由规格驱动，注册表不另造控件族。
    /// 位置不落盘——每次打开（含同键再开）窗口左上角落在当前鼠标屏幕坐标，越界钳回屏内并出声。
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
        /// 打开窗口——同键存在即前置并移到鼠标点（不重建、不重置内容）；不存在即实例化壳并按规格装配。
        /// 左上角取当前鼠标屏幕坐标，越界钳回屏内。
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
                Move_To_Mouse(existing, spec.Key);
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
            Move_To_Mouse(window, spec.Key);
            _windows.Add(spec.Key, window);
            window.Show();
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
        /// 关闭窗口——隐藏不销毁（保内容与尺寸）；不存在的键即无操作。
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
        /// 移到鼠标点——窗口左上角取当前鼠标屏幕坐标（尺寸保持现值），越界钳回屏内并出声。
        /// </summary>
        /// <param name="window">窗口。</param>
        /// <param name="key">窗口键（出声用）。</param>
        private void Move_To_Mouse(EDG_Window window, string key)
        {
            ED_Window_Rect rect = window.Get_Window_Rect();
            Vector2I mouse = DisplayServer.MouseGetPosition();
            rect.X = mouse.X;
            rect.Y = mouse.Y;
            Rect2I usable = DisplayServer.ScreenGetUsableRect();
            bool clamped = Clamp_Rect(ref rect, usable.Size.X, usable.Size.Y);
            if (clamped == true)
            {
                GD.PushWarning("窗口注册表 ｜ 位置越界已钳回屏内 ｜ " + key);
                EDG_Log.Add(EDG_Log.Level_Warn, "窗口位置越界已钳回屏内 ｜ " + key);
            }
            window.Set_Window_Rect(rect);
        }

        /// <summary>
        /// 越界钳回屏内——整窗必须落在屏幕内；屏幕尺寸非正（未知）时跳过并返回 false。
        /// </summary>
        /// <param name="rect">位置尺寸（就地改写）。</param>
        /// <param name="screen_width">屏幕可用宽度。</param>
        /// <param name="screen_height">屏幕可用高度。</param>
        /// <returns>发生了钳制返回 true（出声由调用方做）。</returns>
        private static bool Clamp_Rect(ref ED_Window_Rect rect, int screen_width, int screen_height)
        {
            if (screen_width <= 0 || screen_height <= 0)
            {
                return false;
            }
            bool clamped = false;
            if (rect.Width < 1)
            {
                rect.Width = 1;
                clamped = true;
            }
            if (rect.Height < 1)
            {
                rect.Height = 1;
                clamped = true;
            }
            if (rect.Width > screen_width)
            {
                rect.Width = screen_width;
                clamped = true;
            }
            if (rect.Height > screen_height)
            {
                rect.Height = screen_height;
                clamped = true;
            }
            if (rect.X < 0)
            {
                rect.X = 0;
                clamped = true;
            }
            if (rect.Y < 0)
            {
                rect.Y = 0;
                clamped = true;
            }
            int max_x = screen_width - rect.Width;
            int max_y = screen_height - rect.Height;
            if (rect.X > max_x)
            {
                rect.X = max_x;
                clamped = true;
            }
            if (rect.Y > max_y)
            {
                rect.Y = max_y;
                clamped = true;
            }
            return clamped;
        }
    }
}
