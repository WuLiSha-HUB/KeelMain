using System;
using System.Globalization;
using System.IO;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 校验器——`docs/entity-set.md` §八 十三条 + 内核调用门禁扫描（`docs/editor.md` §三）。
    /// 十三条的判定落在装载期：`KRT_Entity_Set.Load` 任一失败即整包拒，故装载通过即十三条全过；
    /// 唯一例外是第 11 条（deco 实例引用的类型号），它跨两个文件，由工作区在装载后复核。
    /// 门禁扫描是编辑器侧唯一自持的部分——扫源码文本，命中所禁的内核调用即判红。
    /// </summary>
    public static class ED_Checker
    {
        /// <summary>
        /// 只有 Core 自己的源码后缀参与门禁扫描——别处（测试 / GUI）不在射程。
        /// </summary>
        private const string Source_Pattern = "*.cs";

        /// <summary>
        /// 跑完整套校验。
        /// </summary>
        /// <param name="workspace">工作区。</param>
        /// <param name="report">多行报告。</param>
        /// <returns>全绿返回 true；任一红返回 false。</returns>
        public static bool Run(ED_Workspace workspace, out string report)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#Check" + Format_Keys.Line_End);
            builder.Append("数据目录:" + workspace.Data_Dir + Format_Keys.Line_End);
            bool ok = true;
            Append_Entity_Checks(builder, workspace, ref ok);
            Append_Gate_Checks(builder, workspace.Runtime.File_IO, ref ok);
            report = builder.ToString();
            return ok;
        }

        /// <summary>
        /// 追加十三条校验结果。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="workspace">工作区。</param>
        /// <param name="ok">总体结论（通过引用回写）。</param>
        private static void Append_Entity_Checks(StringBuilder builder, ED_Workspace workspace, ref bool ok)
        {
            string[] titles = new string[13];
            titles[0] = "协议 MAJOR 与程序集一致";
            titles[1] = "类型号唯一且小于水位";
            titles[2] = "类型行三段齐备";
            titles[3] = "键合法（非空 · 无点分 · 无空白 · 无保留字符）";
            titles[4] = "类别属七类之一";
            titles[5] = "资产号已登记";
            titles[6] = "参数行四段齐备且值可解析";
            titles[7] = "参数键属本类别允许集";
            titles[8] = "本类别必填参数齐备";
            titles[9] = "包内类型键 / 参数键 / 资产键不重复";
            titles[10] = "deco 实例类型号在统一类型表内存在";
            titles[11] = "参数号在类型内从 1 连续";
            titles[12] = "引用型参数指向的类型存在且类别匹配";
            if (workspace.Loaded == false)
            {
                builder.Append("  [FAIL] 装载期整体拒绝 ｜ " + workspace.Last_Error + Format_Keys.Line_End);
                builder.Append("  （十三条未逐项判定——装载期首个失败即整包拒，报错即该条）" + Format_Keys.Line_End);
                ok = false;
                return;
            }
            for (int i = 0; i < titles.Length; i = i + 1)
            {
                string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                if (i == 10 && workspace.Deco_Type_Mismatch_Count > 0)
                {
                    builder.Append("  [FAIL] " + number + " " + titles[i] + " ｜ 不匹配 "
                        + workspace.Deco_Type_Mismatch_Count.ToString(CultureInfo.InvariantCulture) + " 条"
                        + Format_Keys.Line_End);
                    ok = false;
                    continue;
                }
                builder.Append("  [OK] " + number + " " + titles[i] + Format_Keys.Line_End);
            }
        }

        /// <summary>
        /// 追加内核调用门禁扫描结果——扫 Core 源码文本，命中所禁标识符即红。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="ok">总体结论（通过引用回写）。</param>
        private static void Append_Gate_Checks(StringBuilder builder, I_File_IO io, ref bool ok)
        {
            string? source_dir = ED_Data_Locator.Find_Core_Source_Dir(io);
            if (source_dir == null)
            {
                builder.Append("  [FAIL] 内核调用门禁 ｜ 未找到 Core 源码目录（dll 形态不可扫）" + Format_Keys.Line_End);
                ok = false;
                return;
            }
            string[] forbidden = new string[6];
            forbidden[0] = "K_Core";
            forbidden[1] = "Create_Cats";
            forbidden[2] = "Create_Dogs";
            forbidden[3] = "Create_State";
            forbidden[4] = "Create_Modal";
            forbidden[5] = "Open_Session";
            string[] files = Directory.GetFiles(source_dir, Source_Pattern, SearchOption.AllDirectories);
            int hit_count = 0;
            StringBuilder hits = new StringBuilder();
            for (int f = 0; f < files.Length; f = f + 1)
            {
                if (Is_Compile_Output(files[f]) == true)
                {
                    continue;
                }
                hit_count = hit_count + Scan_File(io, files[f], forbidden, hits);
            }
            if (hit_count == 0)
            {
                builder.Append("  [OK] 内核调用门禁 ｜ 禁词 0 命中（源文件 "
                    + files.Length.ToString(CultureInfo.InvariantCulture) + " 个）" + Format_Keys.Line_End);
                return;
            }
            builder.Append("  [FAIL] 内核调用门禁 ｜ 命中 " + hit_count.ToString(CultureInfo.InvariantCulture)
                + " 处（禁止在 Core 内构造内核 / 开会话 / 创建单元）" + Format_Keys.Line_End);
            builder.Append(hits.ToString());
            ok = false;
        }

        /// <summary>
        /// 扫一个文件的禁词命中——跳过整行注释与字符串字面量（禁词表自身、日志文本都不算代码引用）。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="path">源文件。</param>
        /// <param name="forbidden">禁词表。</param>
        /// <param name="hits">命中明细缓冲。</param>
        /// <returns>命中条数。</returns>
        private static int Scan_File(I_File_IO io, string path, string[] forbidden, StringBuilder hits)
        {
            string[] lines = io.Read_Text(path).Split(Format_Keys.Line_End);
            int count = 0;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimStart();
                if (line.StartsWith("//", StringComparison.Ordinal) == true)
                {
                    continue;
                }
                string code = Strip_Strings(line);
                for (int w = 0; w < forbidden.Length; w = w + 1)
                {
                    if (code.Contains(forbidden[w], StringComparison.Ordinal) == false)
                    {
                        continue;
                    }
                    hits.Append("    " + Path.GetFileName(path) + ":"
                        + (i + 1).ToString(CultureInfo.InvariantCulture) + " ｜ " + forbidden[w]
                        + Format_Keys.Line_End);
                    count = count + 1;
                    break;
                }
            }
            return count;
        }
        /// <summary>
        /// 剥离字符串字面量——禁词表里的字面量与日志文案不算代码引用。
        /// </summary>
        /// <param name="line">源代码行。</param>
        /// <returns>把双引号内字符替换为空格后的行（长度不变）。</returns>
        private static string Strip_Strings(string line)
        {
            char[] chars = line.ToCharArray();
            bool in_string = false;
            bool escape = false;
            for (int i = 0; i < chars.Length; i = i + 1)
            {
                char c = chars[i];
                if (in_string == true)
                {
                    chars[i] = ' ';
                    if (escape == true)
                    {
                        escape = false;
                        continue;
                    }
                    if (c == '\\')
                    {
                        escape = true;
                        continue;
                    }
                    if (c == '"')
                    {
                        in_string = false;
                    }
                    continue;
                }
                if (c == '"')
                {
                    in_string = true;
                    chars[i] = ' ';
                }
            }
            return new string(chars);
        }

        /// <summary>
        /// 判断是否编译产物目录下的文件——bin / obj 里的生成代码不属于门禁射程。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>属于编译产物返回 true。</returns>
        private static bool Is_Compile_Output(string path)
        {
            string marker = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            if (path.Contains(marker, StringComparison.Ordinal) == true)
            {
                return true;
            }
            marker = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
            return path.Contains(marker, StringComparison.Ordinal);
        }
    }
}
