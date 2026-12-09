using System.Collections.Generic;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 撤销栈——编辑模型的深拷贝快照栈（`docs/editor.md` §13.7）。
    /// 每个编辑动作**之前**入栈一份快照；撤销 = 弹出栈顶并用它就地恢复模型。
    /// 栈深有上限，超限丢最旧——上限是内存预算，不是语义边界。
    /// </summary>
    public sealed class ED_Edit_Stack
    {
        /// <summary>
        /// 栈深上限——超限时丢弃最旧一帧。
        /// </summary>
        public const int Depth_Limit = 50;

        /// <summary>
        /// 快照帧——按入栈顺序存放，队首最旧。
        /// </summary>
        private readonly List<ED_Edit_Model> _frames;

        /// <summary>
        /// 构造空的撤销栈。
        /// </summary>
        public ED_Edit_Stack()
        {
            _frames = new List<ED_Edit_Model>();
        }

        /// <summary>
        /// 当前可撤销帧数。
        /// </summary>
        public int Count
        {
            get
            {
                return _frames.Count;
            }
        }

        /// <summary>
        /// 是否有可撤销的帧。
        /// </summary>
        public bool Can_Undo
        {
            get
            {
                return _frames.Count > 0;
            }
        }

        /// <summary>
        /// 入栈一份模型快照——深拷贝，调用方后续修改模型不影响本帧。
        /// </summary>
        /// <param name="model">当前模型。</param>
        public void Push(ED_Edit_Model model)
        {
            if (_frames.Count >= Depth_Limit)
            {
                _frames.RemoveAt(0);
            }
            _frames.Add(model.Clone());
        }

        /// <summary>
        /// 弹出栈顶快照——空栈返回 null。
        /// </summary>
        /// <returns>快照；空栈为 null。</returns>
        public ED_Edit_Model? Pop()
        {
            if (_frames.Count == 0)
            {
                return null;
            }
            int last = _frames.Count - 1;
            ED_Edit_Model frame = _frames[last];
            _frames.RemoveAt(last);
            return frame;
        }

        /// <summary>
        /// 清空栈——保存成功后调用（已落盘的形态不可撤销）。
        /// </summary>
        public void Clear()
        {
            _frames.Clear();
        }
    }
}
