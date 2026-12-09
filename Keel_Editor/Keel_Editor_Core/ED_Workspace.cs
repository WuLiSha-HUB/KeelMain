using System;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 编辑器工作区——三包装载与环境自省的唯一入口（CLI 与 GUI 共用，零 Godot）。
    /// 装载顺序：实体数据集 → 地图 → 装饰物；任一步失败即整体标记未就绪，已装载的保留。
    /// 🔴 只装载数据，不构造内核实例：本类不得出现 `K_Core` / `Open_Session` / `Create_*`
    /// （门禁由 `cli check` 做引用扫描，见 docs/editor.md §三）。
    /// </summary>
    public sealed class ED_Workspace
    {
        /// <summary>
        /// 运行环境——进程级装载器（地图 / 数据集 / 装饰物）。
        /// </summary>
        public KRT_Runtime Runtime
        {
            get;
        }

        /// <summary>
        /// 数据目录绝对路径——定位失败时为空串。
        /// </summary>
        public string Data_Dir
        {
            get;
        }

        /// <summary>
        /// 三包是否全部装载成功。
        /// </summary>
        public bool Loaded
        {
            get;
        }

        /// <summary>
        /// 最近一次装载诊断——失败原因或告警；完全干净时为空串。
        /// </summary>
        public string Last_Error
        {
            get;
        }

        /// <summary>
        /// 装饰物实例引用了未登记类型（或类别不是 deco）的条数——跨文件校验产物。
        /// 非 0 表示 `deco_base.bin` 与 `entity_base.txt` 不同批，须重导出。
        /// </summary>
        public int Deco_Type_Mismatch_Count
        {
            get;
        }

        /// <summary>
        /// 构造工作区——只允许 <see cref="Load_Default"/> 走通装载后调用。
        /// </summary>
        /// <param name="runtime">运行环境。</param>
        /// <param name="data_dir">数据目录。</param>
        /// <param name="loaded">是否全部装载成功。</param>
        /// <param name="last_error">诊断。</param>
        /// <param name="deco_type_mismatch_count">装饰物类型号不匹配条数。</param>
        private ED_Workspace(KRT_Runtime runtime, string data_dir, bool loaded, string last_error, int deco_type_mismatch_count)
        {
            Runtime = runtime;
            Data_Dir = data_dir;
            Loaded = loaded;
            Last_Error = last_error;
            Deco_Type_Mismatch_Count = deco_type_mismatch_count;
        }

        /// <summary>
        /// 按默认规则装载三包——自可执行目录上溯找 `Data/`。
        /// </summary>
        /// <returns>工作区（可能未就绪，看 <see cref="Loaded"/> 与 <see cref="Last_Error"/>）。</returns>
        public static ED_Workspace Load_Default()
        {
            KRT_File_IO io = new KRT_File_IO();
            string? data_dir = ED_Data_Locator.Find_Data_Dir(io);
            if (data_dir == null)
            {
                KRT_Runtime runtime = new KRT_Runtime(false);
                return new ED_Workspace(runtime, string.Empty, false, "未找到数据目录 " + ED_Data_Locator.Data_Dir_Name, 0);
            }
            return Load_From(data_dir);
        }

        /// <summary>
        /// 从指定数据目录装载三包——供 CLI 显式指定路径（默认走上溯定位）。
        /// </summary>
        /// <param name="data_dir">数据目录绝对路径。</param>
        /// <returns>工作区（可能未就绪，看 <see cref="Loaded"/> 与 <see cref="Last_Error"/>）。</returns>
        public static ED_Workspace Load_From(string data_dir)
        {
            KRT_Runtime runtime = new KRT_Runtime(false);
            if (string.IsNullOrEmpty(data_dir) == true || runtime.File_IO.Directory_Exists(data_dir) == false)
            {
                return new ED_Workspace(runtime, data_dir ?? string.Empty, false, "数据目录不存在 ｜ " + data_dir, 0);
            }
            string dir = data_dir;
            StringBuilder errors = new StringBuilder();
            bool loaded = true;

            string? entity_path = Path_Or_Null(runtime.File_IO, dir, ED_Data_Locator.Entity_File_Name);
            if (entity_path == null)
            {
                loaded = false;
                Append_Error(errors, "实体数据集不存在 ｜ " + ED_Data_Locator.Entity_File_Name);
            }
            else if (runtime.Load_Entity_Set(entity_path) == false)
            {
                loaded = false;
                Append_Error(errors, runtime.Entity_Last_Error);
            }

            string? map_path = Path_Or_Null(runtime.File_IO, dir, ED_Data_Locator.Map_File_Name);
            if (map_path == null)
            {
                loaded = false;
                Append_Error(errors, "地图不存在 ｜ " + ED_Data_Locator.Map_File_Name);
            }
            else if (runtime.Load_Map(map_path) == false)
            {
                loaded = false;
                Append_Error(errors, runtime.Map_Last_Error);
            }

            string? deco_path = Path_Or_Null(runtime.File_IO, dir, ED_Data_Locator.Deco_File_Name);
            if (deco_path == null)
            {
                loaded = false;
                Append_Error(errors, "装饰物不存在 ｜ " + ED_Data_Locator.Deco_File_Name);
            }
            else if (runtime.Load_Deco_Set(deco_path) == false)
            {
                loaded = false;
                Append_Error(errors, runtime.Deco_Last_Error);
            }

            int mismatch = Count_Deco_Type_Mismatch(runtime);
            if (mismatch > 0)
            {
                Append_Error(errors, "装饰物类型号不匹配 " + mismatch + " 条（deco_base.bin 与 entity_base.txt 不同批）");
            }
            return new ED_Workspace(runtime, data_dir, loaded, errors.ToString(), mismatch);
        }

        /// <summary>
        /// 跨文件校验——装饰物实例的类型号必须在实体数据集中存在且类别为 deco。
        /// </summary>
        /// <param name="runtime">运行环境。</param>
        /// <returns>不匹配条数。</returns>
        private static int Count_Deco_Type_Mismatch(KRT_Runtime runtime)
        {
            I_Deco_Set deco = runtime.Deco_Set;
            I_Entity_Set entities = runtime.Entity_Set;
            int count = 0;
            for (int i = 0; i < deco.Count; i = i + 1)
            {
                Deco_Instance? instance = deco.Get_Instance(i);
                if (instance == null)
                {
                    continue;
                }
                int type_id = instance.Value.Type_Id;
                if (entities.Get_Type_Key(type_id).Length == 0)
                {
                    count = count + 1;
                    continue;
                }
                if (entities.Get_Category(type_id) != Entity_Category.Deco)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 拼数据文件路径——文件不存在返回 null。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="data_dir">数据目录。</param>
        /// <param name="file_name">文件名。</param>
        /// <returns>绝对路径；不存在为 null。</returns>
        private static string? Path_Or_Null(I_File_IO io, string data_dir, string file_name)
        {
            string path = System.IO.Path.Combine(data_dir, file_name);
            if (io.Exists(path) == false)
            {
                return null;
            }
            return path;
        }

        /// <summary>
        /// 追加一条诊断。
        /// </summary>
        /// <param name="builder">缓冲。</param>
        /// <param name="message">消息。</param>
        private static void Append_Error(StringBuilder builder, string message)
        {
            if (builder.Length > 0)
            {
                builder.Append(" ； ");
            }
            builder.Append(message);
        }

        /// <summary>
        /// 生成装载摘要——CLI 的 `load` 输出与 GUI 状态栏共用同一份文本。
        /// </summary>
        /// <returns>多行摘要。</returns>
        public string Get_Summary()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("keel_editor " + ED_App_Info.Get_Version() + " ｜ 协议 " + KRT_Text.Protocol_Text + "\n");
            builder.Append("数据目录: " + Data_Dir + "\n");
            builder.Append("实体数据集: 类型 " + Runtime.Entity_Set.Type_Count
                + " ｜ 资产 " + Runtime.Entity_Set.Asset_Count
                + " ｜ 水位 " + Runtime.Entity_Set.Next_Type_Id
                + " ｜ 指纹 " + Runtime.Entity_Set.Hash + "\n");
            builder.Append("地图: " + Runtime.Map.Name
                + " ｜ " + Runtime.Map.Size_X + "×" + Runtime.Map.Size_Y
                + " ｜ 地形 " + Runtime.Map.Terrain_Count
                + " ｜ 指纹 " + Runtime.Map.Hash + "\n");
            builder.Append("装饰物: 实例 " + Runtime.Deco_Set.Count
                + " ｜ 类型号不匹配 " + Deco_Type_Mismatch_Count + "\n");
            builder.Append(Loaded == true ? "状态: 就绪" : "状态: 未就绪");
            if (Last_Error.Length > 0)
            {
                builder.Append(" ｜ " + Last_Error);
            }
            return builder.ToString();
        }
    }
}
