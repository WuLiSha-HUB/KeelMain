using System;
using Keel_Editor_Core;

namespace Keel_Editor_Cli
{
    /// <summary>
    /// 编辑器命令行入口——Agent 面薄壳，零 UI、零 Godot、零业务逻辑。
    /// 四命令：`load`（装载三包出摘要）· `list`（按类别列类型）· `dump`（导出实体数据集标准格式全文）· `check`（十三条校验 + 内核调用门禁）。
    /// 另有 `migrate-deco`（一次性迁移工具）。
    /// </summary>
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
                Console.WriteLine("用法：load | list | dump | check [数据目录]");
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
            if (string.Equals(command, "migrate-deco", StringComparison.Ordinal) == true)
            {
                return Run_Migrate(args);
            }
            Console.Error.WriteLine("未知命令：" + command);
            return 2;
        }

        /// <summary>
        /// 迁移 deco 类型表到统一实体数据集——覆盖写两个文件（一次性操作）。
        /// </summary>
        /// <param name="args">命令与参数（可选数据目录）。</param>
        /// <returns>退出码。</returns>
        private static int Run_Migrate(string[] args)
        {
            string? data_dir = args.Length >= 2 ? args[1] : ED_Data_Locator.Find_Data_Dir();
            if (data_dir == null)
            {
                Console.Error.WriteLine("未找到数据目录");
                return 1;
            }
            ED_Deco_Migrator.Result result = ED_Deco_Migrator.Migrate(data_dir);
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
    }
}
