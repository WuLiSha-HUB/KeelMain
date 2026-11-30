using System;

namespace Keel_Tree
{
    /// <summary>
    /// 状态快照——数据区整区文本 + 对应帧号，复原的统一输入。
    /// 文本形态即落盘文件（Kind:Snapshot）；帧号为已执行到的帧，复原后自下一帧起继续推进。
    /// </summary>
    public readonly struct Core_Snapshot
    {
        /// <summary>
        /// 已执行到的帧号——起点 -1 表示装配完成、尚未推进任何帧。
        /// </summary>
        public int Frame_Index
        {
            get;
        }

        /// <summary>
        /// 数据区整区文本——落盘文件的全文，可直接喂给整区恢复。
        /// </summary>
        public string Pack_Text
        {
            get;
        }

        /// <summary>
        /// 构造快照。
        /// </summary>
        /// <param name="frame_index">已执行到的帧号。</param>
        /// <param name="pack_text">数据区整区文本。</param>
        private Core_Snapshot(int frame_index, string pack_text)
        {
            Frame_Index = frame_index;
            Pack_Text = pack_text;
        }

        /// <summary>
        /// 由帧号与整区文本构造快照。
        /// </summary>
        /// <param name="frame_index">已执行到的帧号。</param>
        /// <param name="pack_text">数据区整区文本；null 或空串一律拒绝（空文本不构成有效状态）。</param>
        /// <returns>快照。</returns>
        public static Core_Snapshot Of(int frame_index, string pack_text)
        {
            if (string.IsNullOrEmpty(pack_text) == true)
            {
                throw new ArgumentException("快照文本不可为空", "pack_text");
            }
            return new Core_Snapshot(frame_index, pack_text);
        }
    }
}
