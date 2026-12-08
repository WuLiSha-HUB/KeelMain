using System;
using Keel_Editor_Core;

namespace Keel_Editor_Cli
{
    /// <summary>
    /// 编辑器命令行入口——Agent 面薄壳，零 UI、零 Godot、零业务逻辑。
    /// 本轮落地 `load`（装载三包并出摘要）；`list` / `dump` / `check` 在 K69 落地。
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
                Console.WriteLine("keel_editor_cli " + EDC_App_Info.Get_Version());
                Console.WriteLine("用法：load | list | dump | check（list / dump / check 待 K69 落地）");
                return 0;
            }
            string command = args[0];
            if (string.Equals(command, "load", StringComparison.Ordinal) == true)
            {
                if (args.Length >= 2)
                {
                    return Run_Load_From(args[1]);
                }
                return Run_Load();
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
            string? data_dir = args.Length >= 2 ? args[1] : EDC_Data_Locator.Find_Data_Dir();
            if (data_dir == null)
            {
                Console.Error.WriteLine("未找到数据目录");
                return 1;
            }
            EDC_Deco_Migrator.Result result = EDC_Deco_Migrator.Migrate(data_dir);
            Console.WriteLine(result.Message);
            if (result.Ok == false)
            {
                return 1;
            }
            return 0;
        }

        /// <summary>
        /// 装载三包并打印摘要——未就绪时返 1（失败可见，不静默回 0）。
        /// </summary>
        /// <returns>退出码。</returns>
        private static int Run_Load()
        {
            return Report(EDC_Workspace.Load_Default());
        }

        /// <summary>
        /// 从指定数据目录装载并打印摘要。
        /// </summary>
        /// <param name="data_dir">数据目录绝对路径。</param>
        /// <returns>退出码。</returns>
        private static int Run_Load_From(string data_dir)
        {
            return Report(EDC_Workspace.Load_From(data_dir));
        }

        /// <summary>
        /// 打印摘要并给出退出码——未就绪返 1（失败可见，不静默回 0）。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <returns>退出码。</returns>
        private static int Report(EDC_Workspace workspace)
        {
            Console.WriteLine(workspace.Get_Summary());
            if (workspace.Loaded == false)
            {
                return 1;
            }
            return 0;
        }
    }
}
