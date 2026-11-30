namespace Keel_Tree
{
    /// <summary>
    /// 帧回读契约——把录像的帧数据还原成帧序列，供复原与回放使用。
    /// 与帧落盘共用同一份解析规则（禁双份规则：写侧与读侧分家会让逐字节比对分叉）。
    /// 稀疏规则的逆运算：录像只写有内容的帧，读回时跳空的帧号一律按空帧补齐。
    /// </summary>
    public interface I_Frame_Reader
    {
        /// <summary>
        /// 读取录像的帧序列——自第 0 帧起，缺失的帧号按空帧补齐。
        /// </summary>
        /// <param name="dir_path">运行目录（含 frames.txt）。</param>
        /// <param name="rows">帧序列；下标即帧号，长度为「终帧号 + 1」。</param>
        /// <returns>读取结果；失败时不写出 rows。</returns>
        Frame_Read_Result Read_Frames(string dir_path, out Frame_Row[] rows);

        /// <summary>
        /// 读取一份状态快照文件——按帧号定位 snapshot_&lt;帧号&gt;.txt，返回文件全文。
        /// 起点包（装配完成态）的帧号为 -1。
        /// </summary>
        /// <param name="dir_path">运行目录。</param>
        /// <param name="frame_index">快照帧号。</param>
        /// <param name="snapshot_text">快照文件全文；失败时不写出。</param>
        /// <returns>读取结果（缺失 / 格式非法 / 成功）。</returns>
        Frame_Read_Result Read_Snapshot(string dir_path, int frame_index, out string snapshot_text);
    }
}
