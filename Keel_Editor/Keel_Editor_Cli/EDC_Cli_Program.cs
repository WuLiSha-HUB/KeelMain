using System;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor_Cli
{
    /// <summary>编辑器命令行入口——Agent 面薄壳，零 UI、零 Godot、零业务逻辑。
    /// 基本命令：`load`（装载三包出摘要）· `list`（按类别列类型）· `dump`（导出实体数据集标准格式全文）· `check`（十三条校验 + 内核调用门禁）。
    /// 编辑命令：`save` · `place` / `remove` / `move`（装饰物）· `map-set`（地图原子笔，三写面 · K125）· `map-brush`（笔刷落笔，三层 · K129）· `map-op`（行为封装 · K135）。
    /// 另有 `migrate-deco`（一次性迁移工具）。</summary>
    public static class EDC_Cli_Program
    {
        /// <summary>
        /// 进程入口。
        /// </summary>
        /// <param name="args">命令与参数。</param>
        /// <returns>进程退出码——0 成功；1 装载未就绪；2 命令未知。</returns>
        public static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("keel_editor_cli " + ED_App_Info.Get_Version());
                Console.WriteLine("用法：load | list | dump | check | save [数据目录]");
                Console.WriteLine("      place <类型号> <x> <y> <z> [数据目录]");
                Console.WriteLine("      remove <实例序号> [数据目录]");
                Console.WriteLine("      move <实例序号> <x> <y> <z> [数据目录]");
                Console.WriteLine("      map-set <层> <x> <y> <值> [数据目录]（层取 pass | terrain | height）");
                Console.WriteLine("      map-brush <层> <笔刷类型> <x> <y> <值> [数据目录]（层同上 · 类型 point / circle_1..8 / rect_3_3..7_7）");
                Console.WriteLine("      map-op <行为名> <层> <笔刷类型> <x> <y> [数据目录]（行为名 flatten · 层同上 · 笔刷类型同上）");
                // Console.WriteLine("      map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]");
                return 0;
            }
            string command = args[0];
            if (string.Equals(command, "load", StringComparison.Ordinal) == true)
            {
                return Report(Get_Workspace(args));
            }
            if (string.Equals(command, "list", StringComparison.Ordinal) == true)
            {
                return Report_List(Get_Workspace(args));
            }
            if (string.Equals(command, "dump", StringComparison.Ordinal) == true)
            {
                return Report_Dump(Get_Workspace(args));
            }
            if (string.Equals(command, "check", StringComparison.Ordinal) == true)
            {
                return Report_Check(Get_Workspace(args));
            }
            if (string.Equals(command, "save", StringComparison.Ordinal) == true)
            {
                return Run_Save(args);
            }
            if (string.Equals(command, "place", StringComparison.Ordinal) == true)
            {
                return Run_Place(args);
            }
            if (string.Equals(command, "remove", StringComparison.Ordinal) == true)
            {
                return Run_Remove(args);
            }
            if (string.Equals(command, "move", StringComparison.Ordinal) == true)
            {
                return Run_Move(args);
            }
            if (string.Equals(command, "map-set", StringComparison.Ordinal) == true)
            {
                return Run_Map_Set(args);
            }
            if (string.Equals(command, "map-brush", StringComparison.Ordinal) == true)
            {
                return Run_Map_Brush(args);
            }
            if (string.Equals(command, "map-op", StringComparison.Ordinal) == true)
            {
                return Run_Map_Op(args);
            }
            /*
            if (string.Equals(command, "map-render", StringComparison.Ordinal) == true)
            {
                return Run_Map_Render(args);
            }
            */
            if (string.Equals(command, "migrate-deco", StringComparison.Ordinal) == true)
            {
                return Run_Migrate(args);
            }
            Console.Error.WriteLine("未知命令：" + command);
            return 2;
        }

        /*
        /// <summary>
        /// CLI 地形渲染（K99）——相机四参 → 地形 PNG（只画地形 · debug 开则叠加 debug 五层线框）。
        /// 参数：map-render &lt;焦点X&gt; &lt;焦点Y&gt; &lt;距离&gt; &lt;偏航&gt; &lt;俯仰&gt; &lt;宽&gt; &lt;高&gt; &lt;输出路径&gt; [debug] [数据目录]。
        /// </summary>
        /// <param name="args">命令与参数。</param>
        /// <returns>退出码——0 成功；1 未就绪 / 渲染失败 / 写盘失败；2 参数错。</returns>
        private static int Run_Map_Render(string[] args)
        {
            if (args.Length < 9)
            {
                Console.Error.WriteLine("参数不足 ｜ map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]");
                return 2;
            }
            int focus_x = 0;
            int focus_y = 0;
            int distance = 0;
            int yaw = 0;
            int pitch = 0;
            int width = 0;
            int height = 0;
            if (Try_Parse_Int(args[1], out focus_x) == false || Try_Parse_Int(args[2], out focus_y) == false
                || Try_Parse_Int(args[3], out distance) == false || Try_Parse_Int(args[4], out yaw) == false
                || Try_Parse_Int(args[5], out pitch) == false || Try_Parse_Int(args[6], out width) == false
                || Try_Parse_Int(args[7], out height) == false)
            {
                Console.Error.WriteLine("参数须为整数 ｜ map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]");
                return 2;
            }
            string output_path = args[8];
            bool debug = false;
            string? data_dir = null;
            int cursor = 9;
            if (cursor < args.Length && string.Equals(args[cursor], "debug", StringComparison.Ordinal) == true)
            {
                debug = true;
                cursor = cursor + 1;
            }
            if (cursor < args.Length)
            {
                data_dir = args[cursor];
                cursor = cursor + 1;
            }
            if (cursor < args.Length)
            {
                Console.Error.WriteLine("参数过多 ｜ 多余 " + (args.Length - cursor)
                    + " 项 ｜ map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(data_dir);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("地图渲染失败 ｜ 数据未就绪 ｜ " + workspace.Last_Error);
                return 1;
            }
            ED_Camera_State camera = new ED_Camera_State();
            camera.Focus_X = focus_x;
            camera.Focus_Y = focus_y;
            camera.Distance = distance;
            camera.Yaw = yaw;
            camera.Pitch = pitch;
            ED_Camera_State.Clamp(ref camera);
            KRT_File_IO io = new KRT_File_IO();
            string? assets_dir = ED_Data_Locator.Find_Terrain_Assets_Dir(io);
            string assets = string.Empty;
            if (assets_dir != null)
            {
                assets = assets_dir;
            }
            byte[] rgba = new byte[0];
            string error = string.Empty;
            ED_Render_Result result = ED_Map_Renderer.Render(workspace.Runtime.Map, workspace.Runtime.Entity_Set,
                workspace.Runtime.Deco_Set, camera, width, height, debug, assets, io, out rgba, out error);
            if (result != ED_Render_Result.Render_OK)
            {
                Console.Error.WriteLine("地图渲染失败 ｜ " + error);
                return 1;
            }
            if (error.Length > 0)
            {
                Console.Error.WriteLine("地图渲染告警 ｜ " + error);
            }
            if (ED_Png_Writer.Write(output_path, width, height, rgba, io, out error) == false)
            {
                Console.Error.WriteLine("地图渲染写盘失败 ｜ " + error);
                return 1;
            }
            string debug_text = "关";
            if (debug == true)
            {
                debug_text = "五层";
            }
            Console.WriteLine("map_render ｜ 尺寸 " + width + "×" + height
                + " ｜ 焦点 " + camera.Focus_X + "," + camera.Focus_Y
                + " ｜ 距离 " + camera.Distance + " ｜ 偏航 " + camera.Yaw + " ｜ 俯仰 " + camera.Pitch
                + " ｜ debug " + debug_text + " ｜ 输出 " + output_path + " ｜ RGBA " + rgba.LongLength + " B");
            return 0;
        }
        */
        /// <summary>
        /// 迁移 deco 类型表到统一实体数据集——覆盖写两个文件（一次性操作）。
        /// </summary>
        /// <param name="args">命令与参数（可选数据目录）。</param>
        /// <returns>退出码。</returns>
        private static int Run_Migrate(string[] args)
        {
            KRT_File_IO io = new KRT_File_IO();
            string? data_dir = args.Length >= 2 ? args[1] : ED_Data_Locator.Find_Data_Dir(io);
            if (data_dir == null)
            {
                Console.Error.WriteLine("未找到数据目录");
                return 1;
            }
            ED_Deco_Migrator.Result result = ED_Deco_Migrator.Migrate(io, data_dir);
            Console.WriteLine(result.Message);
            if (result.Ok == false)
            {
                return 1;
            }
            return 0;
        }

        /// <summary>
        /// 打印摘要并给出退出码——未就绪返 1（失败可见，不静默回 0）。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <returns>退出码。</returns>
        private static int Report(ED_Workspace workspace)
        {
            Console.WriteLine(workspace.Get_Summary());
            if (workspace.Loaded == false)
            {
                return 1;
            }
            return 0;
        }
        /// <summary>
        /// 取工作区——带参数用显式数据目录，否则走上溯定位。
        /// </summary>
        /// <param name="args">命令与参数。</param>
        /// <returns>工作区（可能未就绪）。</returns>
        private static ED_Workspace Get_Workspace(string[] args)
        {
            if (args.Length >= 2)
            {
                return ED_Workspace.Load_From(args[1]);
            }
            return ED_Workspace.Load_Default();
        }
        /// <summary>
        /// 列类型清单并给出退出码——装载未就绪返 1（失败可见）。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <returns>退出码。</returns>
        private static int Report_List(ED_Workspace workspace)
        {
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            Console.WriteLine(ED_Type_Lister.Render(workspace.Runtime.Entity_Set));
            return 0;
        }
        /// <summary>
        /// 导出实体数据集标准格式全文——装载未就绪返 1。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <returns>退出码。</returns>
        private static int Report_Dump(ED_Workspace workspace)
        {
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            Console.Write(ED_Set_Dump.Render(workspace));
            return 0;
        }
        /// <summary>
        /// 跑校验并给出退出码——全绿 0，任一红 1。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <returns>退出码。</returns>
        private static int Report_Check(ED_Workspace workspace)
        {
            string report;
            bool ok = ED_Checker.Run(workspace, out report);
            Console.WriteLine(report);
            if (ok == true)
            {
                return 0;
            }
            return 1;
        }
        /// <summary>
        /// 保存两份——装载 → 建模型 → 写实体数据集与装饰物（实体失败即中止；装饰物失败回滚实体）。
        /// </summary>
        /// <param name="args">命令与参数（可选数据目录）。</param>
        /// <returns>退出码。</returns>
        private static int Run_Save(string[] args)
        {
            ED_Workspace workspace = Get_Workspace(args);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Edit_Model model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            I_File_IO io = workspace.Runtime.File_IO;
            string entity_path = Data_Path(workspace, ED_Data_Locator.Entity_File_Name);
            string deco_path = Data_Path(workspace, ED_Data_Locator.Deco_File_Name);
            byte[]? backup = null;
            if (io.Exists(entity_path) == true)
            {
                backup = io.Read_Bytes(entity_path);
            }
            string error;
            ED_Edit_Result entity_result = ED_Set_Writer.Write(model, entity_path, io, out error);
            if (entity_result != ED_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
            ED_Edit_Result deco_result = ED_Deco_Writer.Write(model, deco_path, io, out error);
            if (deco_result != ED_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine(Roll_Back(workspace, entity_path, backup));
                return 1;
            }
            Console.WriteLine("已保存两包 ｜ 类型 " + model.Type_Count + " ｜ 资产 " + model.Asset_Count
                + " ｜ 实例 " + model.Instance_Count);
            return 0;
        }
        /// <summary>
        /// 放置一个装饰物实例——装载 → 放置 → 只写装饰物（本命令不改类型表）。
        /// </summary>
        /// <param name="args">place &lt;类型号&gt; &lt;x&gt; &lt;y&gt; &lt;z&gt; [数据目录]。</param>
        /// <returns>退出码。</returns>
        private static int Run_Place(string[] args)
        {
            if (args.Length < 5)
            {
                Console.Error.WriteLine("用法：place <类型号> <x> <y> <z> [数据目录]");
                return 2;
            }
            int type_id;
            int x;
            int y;
            int z;
            if (Try_Parse_Int(args[1], out type_id) == false || Try_Parse_Int(args[2], out x) == false
                || Try_Parse_Int(args[3], out y) == false || Try_Parse_Int(args[4], out z) == false)
            {
                Console.Error.WriteLine("参数须为整数：place <类型号> <x> <y> <z> [数据目录]");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 6 ? args[5] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Edit_Model model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            ED_Edit_Result edited = model.Place_Instance(type_id, x, y, z);
            if (edited != ED_Edit_Result.Edit_OK)
            {
                Console.Error.WriteLine(model.Last_Error);
                return 1;
            }
            return Save_Deco_Only(workspace, model);
        }
        /// <summary>
        /// 删除一个装饰物实例——装载 → 删除 → 只写装饰物。
        /// </summary>
        /// <param name="args">remove &lt;实例序号&gt; [数据目录]。</param>
        /// <returns>退出码。</returns>
        private static int Run_Remove(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("用法：remove <实例序号> [数据目录]");
                return 2;
            }
            int index;
            if (Try_Parse_Int(args[1], out index) == false)
            {
                Console.Error.WriteLine("参数须为整数：remove <实例序号> [数据目录]");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 3 ? args[2] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Edit_Model model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            ED_Edit_Result edited = model.Remove_Instance(index);
            if (edited != ED_Edit_Result.Edit_OK)
            {
                Console.Error.WriteLine(model.Last_Error);
                return 1;
            }
            return Save_Deco_Only(workspace, model);
        }
        /// <summary>
        /// 移动一个装饰物实例——装载 → 移动 → 只写装饰物。
        /// </summary>
        /// <param name="args">move &lt;实例序号&gt; &lt;x&gt; &lt;y&gt; &lt;z&gt; [数据目录]。</param>
        /// <returns>退出码。</returns>
        private static int Run_Move(string[] args)
        {
            if (args.Length < 5)
            {
                Console.Error.WriteLine("用法：move <实例序号> <x> <y> <z> [数据目录]");
                return 2;
            }
            int index;
            int x;
            int y;
            int z;
            if (Try_Parse_Int(args[1], out index) == false || Try_Parse_Int(args[2], out x) == false
                || Try_Parse_Int(args[3], out y) == false || Try_Parse_Int(args[4], out z) == false)
            {
                Console.Error.WriteLine("参数须为整数：move <实例序号> <x> <y> <z> [数据目录]");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 6 ? args[5] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Edit_Model model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            ED_Edit_Result edited = model.Move_Instance(index, x, y, z);
            if (edited != ED_Edit_Result.Edit_OK)
            {
                Console.Error.WriteLine(model.Last_Error);
                return 1;
            }
            return Save_Deco_Only(workspace, model);
        }
        /// <summary>
        /// 地图原子笔——按层走三写面之一（pass 子格 / terrain 格 / height 格点）→ 写回落盘 → 重装回读。
        /// </summary>
        /// <param name="args">map-set &lt;层&gt; &lt;x&gt; &lt;y&gt; &lt;值&gt; [数据目录]（层取 pass | terrain | height）。</param>
        /// <returns>退出码——0 成功；1 拒绝或落盘失败；2 参数错。</returns>
        private static int Run_Map_Set(string[] args)
        {
            if (args.Length < 5)
            {
                Console.Error.WriteLine("用法：map-set <层> <x> <y> <值> [数据目录]（层取 pass | terrain | height）");
                return 2;
            }
            int x;
            int y;
            int value;
            if (Try_Parse_Int(args[2], out x) == false || Try_Parse_Int(args[3], out y) == false
                || Try_Parse_Int(args[4], out value) == false)
            {
                Console.Error.WriteLine("参数须为整数：map-set <层> <x> <y> <值> [数据目录]");
                return 2;
            }
            ED_Map_Layer layer;
            if (Try_Parse_Layer(args[1], out layer) == false)
            {
                Console.Error.WriteLine("未知层：" + args[1] + "（层取 pass | terrain | height）");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 6 ? args[5] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(workspace.Runtime.Map);
            ED_Map_Edit_Result written;
            if (layer == ED_Map_Layer.Pass)
            {
                written = model.Set_Pass_Level(x, y, (Pass_Level)value);
            }
            else if (layer == ED_Map_Layer.Terrain)
            {
                written = model.Set_Terrain(x, y, value);
            }
            else
            {
                written = model.Set_Vertex_Height(x, y, value);
            }
            if (written != ED_Map_Edit_Result.Edit_OK)
            {
                Console.Error.WriteLine("map-set 拒绝 ｜ " + model.Last_Error);
                return 1;
            }
            string path = Data_Path(workspace, ED_Data_Locator.Map_File_Name);
            string summary;
            string error;
            ED_Map_Edit_Result saved = ED_Map_Writer.Write(model, path, workspace.Runtime.File_IO, out summary, out error);
            if (saved != ED_Map_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine("map-set 落盘失败 ｜ " + error);
                return 1;
            }
            Console.WriteLine("地图已写入 ｜ 层 " + args[1] + " ｜ 点 (" + x + "," + y + ") ｜ 值 " + value
                + " ｜ 拒绝 " + model.Reject_Count + " ｜ 钳制 " + model.Clamp_Count + " ｜ " + summary);
            return 0;
        }
        /// <summary>
        /// 解析属性层键——键串由 `ED_Map_Prop.Get_Layer_Key` 单点定义，不在此复述。
        /// </summary>
        /// <param name="key">属性层键（pass | terrain | height）。</param>
        /// <param name="layer">解析结果。</param>
        /// <returns>三层之内返回 true。</returns>
        private static bool Try_Parse_Layer(string key, out ED_Map_Layer layer)
        {
            ED_Map_Prop prop = new ED_Map_Prop(0);
            if (string.Equals(key, prop.Get_Layer_Key(ED_Map_Layer.Pass), StringComparison.Ordinal) == true)
            {
                layer = ED_Map_Layer.Pass;
                return true;
            }
            if (string.Equals(key, prop.Get_Layer_Key(ED_Map_Layer.Terrain), StringComparison.Ordinal) == true)
            {
                layer = ED_Map_Layer.Terrain;
                return true;
            }
            if (string.Equals(key, prop.Get_Layer_Key(ED_Map_Layer.Height), StringComparison.Ordinal) == true)
            {
                layer = ED_Map_Layer.Height;
                return true;
            }
            layer = ED_Map_Layer.Terrain;
            return false;
        }
        /// <summary>
        /// 地图笔刷落笔——按笔刷类型取采样集（与 GUI 同一求值入口 `ED_Map_Brush.Get_Points`）→ 逐点走该层原子写面 → 写回落盘 → 重装回读（K129）。
        /// </summary>
        /// <param name="args">map-brush &lt;层&gt; &lt;笔刷类型&gt; &lt;x&gt; &lt;y&gt; &lt;值&gt; [数据目录]。 </param>
        /// <returns>退出码——0 成功；1 写入 0 点或落盘失败；2 参数错。</returns>
        private static int Run_Map_Brush(string[] args)
        {
            if (args.Length < 6)
            {
                Console.Error.WriteLine("用法：map-brush <层> <笔刷类型> <x> <y> <值> [数据目录]（层取 pass | terrain | height · 笔刷类型键取 point / circle_1..8 / rect_3_3..7_7）");
                return 2;
            }
            int x;
            int y;
            int value;
            if (Try_Parse_Int(args[3], out x) == false || Try_Parse_Int(args[4], out y) == false
                || Try_Parse_Int(args[5], out value) == false)
            {
                Console.Error.WriteLine("参数须为整数：map-brush <层> <笔刷类型> <x> <y> <值> [数据目录]");
                return 2;
            }
            ED_Map_Layer layer;
            if (Try_Parse_Layer(args[1], out layer) == false)
            {
                Console.Error.WriteLine("未知层：" + args[1] + "（层取 pass | terrain | height）");
                return 2;
            }
            ED_Map_Brush_Type brush_type;
            if (Try_Parse_Brush_Type(args[2], out brush_type) == false)
            {
                Console.Error.WriteLine("未知笔刷类型：" + args[2] + "（取 point / circle_1..8 / rect_3_3..7_7）");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 7 ? args[6] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(workspace.Runtime.Map);
            int[] points = ED_Map_Brush.Get_Points(layer, brush_type, x, y, model.Size_X, model.Size_Y);
            if (points.Length == 0)
            {
                Console.Error.WriteLine("map-brush 拒绝 ｜ 中心 (" + x + "," + y + ") 图外或笔刷类型无效");
                return 1;
            }
            int stride;
            if (layer == ED_Map_Layer.Pass)
            {
                stride = model.Size_X * I_Map.Sub_Per_Cell;
            }
            else if (layer == ED_Map_Layer.Terrain)
            {
                stride = model.Size_X;
            }
            else
            {
                stride = model.Size_X + 1;
            }
            int written = 0;
            for (int i = 0; i < points.Length; i = i + 1)
            {
                int px = points[i] % stride;
                int py = points[i] / stride;
                ED_Map_Edit_Result edited;
                if (layer == ED_Map_Layer.Pass)
                {
                    edited = model.Set_Pass_Level(px, py, (Pass_Level)value);
                }
                else if (layer == ED_Map_Layer.Terrain)
                {
                    edited = model.Set_Terrain(px, py, value);
                }
                else
                {
                    edited = model.Set_Vertex_Height(px, py, value);
                }
                if (edited == ED_Map_Edit_Result.Edit_OK)
                {
                    written = written + 1;
                }
            }
            if (written == 0)
            {
                Console.Error.WriteLine("map-brush 拒绝 ｜ " + model.Last_Error);
                return 1;
            }
            string path = Data_Path(workspace, ED_Data_Locator.Map_File_Name);
            string summary;
            string error;
            ED_Map_Edit_Result saved = ED_Map_Writer.Write(model, path, workspace.Runtime.File_IO, out summary, out error);
            if (saved != ED_Map_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine("map-brush 落盘失败 ｜ " + error);
                return 1;
            }
            Console.WriteLine("地图已写入 ｜ 层 " + args[1] + " ｜ 笔刷 " + args[2] + " ｜ 中心 (" + x + "," + y + ") ｜ 点 " + written
                + " ｜ 值 " + value + " ｜ 拒绝 " + model.Reject_Count + " ｜ 钳制 " + model.Clamp_Count + " ｜ " + summary);
            return 0;
        }
        /// <summary>
        /// 行为封装——按行为名取实现（`ED_Map_Op_Registry.Get`）→ 套笔刷采样集 → 写回落盘 → 重装回读（K135）。
        /// 参数：map-op &lt;行为名&gt; &lt;层&gt; &lt;笔刷类型&gt; &lt;x&gt; &lt;y&gt; [数据目录]。
        /// </summary>
        /// <param name="args">命令与参数。</param>
        /// <returns>退出码——0 成功；1 行为拒绝或落盘失败；2 参数错。</returns>
        private static int Run_Map_Op(string[] args)
        {
            if (args.Length < 6)
            {
                Console.Error.WriteLine("用法：map-op <行为名> <层> <笔刷类型> <x> <y> [数据目录]（行为名取 flatten · 层取 pass | terrain | height · 笔刷类型键取 point / circle_1..8 / rect_3_3..7_7）");
                return 2;
            }
            int x;
            int y;
            if (Try_Parse_Int(args[4], out x) == false || Try_Parse_Int(args[5], out y) == false)
            {
                Console.Error.WriteLine("参数须为整数：map-op <行为名> <层> <笔刷类型> <x> <y> [数据目录]");
                return 2;
            }
            ED_Map_Layer layer;
            if (Try_Parse_Layer(args[2], out layer) == false)
            {
                Console.Error.WriteLine("未知层：" + args[2] + "（层取 pass | terrain | height）");
                return 2;
            }
            ED_Map_Brush_Type brush_type;
            if (Try_Parse_Brush_Type(args[3], out brush_type) == false)
            {
                Console.Error.WriteLine("未知笔刷类型：" + args[3] + "（取 point / circle_1..8 / rect_3_3..7_7）");
                return 2;
            }
            ED_Map_Op? op = ED_Map_Op_Registry.Get(args[1]);
            if (op == null)
            {
                Console.Error.WriteLine("未知行为：" + args[1] + "（取 flatten）");
                return 2;
            }
            ED_Workspace workspace = Load_Workspace(args.Length >= 7 ? args[6] : null);
            if (workspace.Loaded == false)
            {
                Console.Error.WriteLine("装载未就绪：" + workspace.Last_Error);
                return 1;
            }
            ED_Map_Edit_Model model = ED_Map_Edit_Model.From(workspace.Runtime.Map);
            ED_Map_Op_Args op_args = new ED_Map_Op_Args();
            op_args.Layer = layer;
            op_args.Brush_Type = brush_type;
            op_args.Center_X = x;
            op_args.Center_Y = y;
            op_args.Value = 0;
            ED_Map_Edit_Result applied = op.Apply(model, op_args);
            if (applied != ED_Map_Edit_Result.Edit_OK)
            {
                Console.Error.WriteLine("map-op 拒绝 ｜ 行为 " + args[1] + " ｜ 层 " + args[2] + " ｜ 中心 (" + x + "," + y + ")");
                return 1;
            }
            string path = Data_Path(workspace, ED_Data_Locator.Map_File_Name);
            string summary;
            string error;
            ED_Map_Edit_Result saved = ED_Map_Writer.Write(model, path, workspace.Runtime.File_IO, out summary, out error);
            if (saved != ED_Map_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine("map-op 落盘失败 ｜ " + error);
                return 1;
            }
            Console.WriteLine("地图已写入 ｜ 行为 " + args[1] + " ｜ 层 " + args[2] + " ｜ 笔刷 " + args[3] + " ｜ 中心 (" + x + "," + y + ")"
                + " ｜ 拒绝 " + model.Reject_Count + " ｜ 钳制 " + model.Clamp_Count + " ｜ " + summary);
            return 0;
        }
        /// <summary>
        /// 解析笔刷类型键——键串由 `ED_Map_Brush.Get_Type_Key` 单点定义，不在此复述。
        /// </summary>
        /// <param name="key">笔刷类型键（point / circle_1..8 / rect_3_3..7_7）。</param>
        /// <param name="type">解析结果。</param>
        /// <returns>16 个类型之内返回 true。</returns>
        private static bool Try_Parse_Brush_Type(string key, out ED_Map_Brush_Type type)
        {
            int brush_max = (int)ED_Map_Brush_Type.Rect_7_7;
            for (int code = 0; code <= brush_max; code = code + 1)
            {
                ED_Map_Brush_Type candidate = (ED_Map_Brush_Type)code;
                if (string.Equals(key, ED_Map_Brush.Get_Type_Key(candidate), StringComparison.Ordinal) == true)
                {
                    type = candidate;
                    return true;
                }
            }
            type = ED_Map_Brush_Type.Point;
            return false;
        }
        /// <summary>
        /// 只写装饰物——放置 / 删除 / 移动都不改类型表，实体数据集无需重写（避免跨文件中间态）。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <param name="model">编辑模型。</param>
        /// <returns>退出码。</returns>
        private static int Save_Deco_Only(ED_Workspace workspace, ED_Edit_Model model)
        {
            string deco_path = Data_Path(workspace, ED_Data_Locator.Deco_File_Name);
            string error;
            ED_Edit_Result result = ED_Deco_Writer.Write(model, deco_path, workspace.Runtime.File_IO, out error);
            if (result != ED_Edit_Result.Save_OK)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
            Console.WriteLine("已保存装饰物 ｜ 实例 " + model.Instance_Count + " ｜ " + deco_path);
            return 0;
        }
        /// <summary>
        /// 回滚实体数据集到保存前的字节——装饰物写失败时用，尽力而为。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <param name="entity_path">实体数据集路径。</param>
        /// <param name="backup">保存前的字节；为空表示原文件不存在。</param>
        /// <returns>可读的处置结论。</returns>
        private static string Roll_Back(ED_Workspace workspace, string entity_path, byte[]? backup)
        {
            if (backup == null)
            {
                return "中间态：实体数据集已新建、装饰物未写——请检查后重跑";
            }
            try
            {
                I_File_IO io = workspace.Runtime.File_IO;
                string temporary = entity_path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                io.Write_Durable(temporary, backup);
                io.Move_Replace(temporary, entity_path);
                return "已回滚：实体数据集恢复为保存前状态";
            }
            catch (Exception ex)
            {
                return "回滚失败（" + ex.GetType().Name + "）——实体数据集可能已变更，请人工核对";
            }
        }
        /// <summary>
        /// 取工作区——数据目录为空时走上溯定位。
        /// </summary>
        /// <param name="data_dir">数据目录（可为空）。</param>
        /// <returns>工作区（可能未就绪）。</returns>
        private static ED_Workspace Load_Workspace(string? data_dir)
        {
            if (string.IsNullOrEmpty(data_dir) == true)
            {
                return ED_Workspace.Load_Default();
            }
            return ED_Workspace.Load_From(data_dir!);
        }
        /// <summary>
        /// 拼数据目录下的文件路径——纯字符串运算，不触文件系统。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <param name="file_name">文件名。</param>
        /// <returns>绝对路径。</returns>
        private static string Data_Path(ED_Workspace workspace, string file_name)
        {
            return System.IO.Path.Combine(workspace.Data_Dir, file_name);
        }
        /// <summary>
        /// 解析整数参数——失败即报参数错（不静默回落 0）。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="value">解析结果。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Parse_Int(string text, out int value)
        {
            return int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value);
        }
    }
}
