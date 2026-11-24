using System;
using System.Collections.Generic;
using System.Text;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 数据区实现——四类定长块的注册、取用、释放与台账输出。
    /// </summary>
    internal sealed class Data_Space : I_Data_Space
    {
        /// <summary>
        /// int 块表。
        /// </summary>
        private readonly Dictionary<int, int[]> _int_blocks;

        /// <summary>
        /// long 块表。
        /// </summary>
        private readonly Dictionary<int, long[]> _long_blocks;

        /// <summary>
        /// bool 块表。
        /// </summary>
        private readonly Dictionary<int, bool[]> _bool_blocks;

        /// <summary>
        /// string 块表。
        /// </summary>
        private readonly Dictionary<int, string[]> _str_blocks;

        /// <summary>
        /// 块注释表——跨类型共用一份，同时承担全局 ID 查重。
        /// </summary>
        private readonly Dictionary<int, string> _notes;

        /// <summary>
        /// 构造空数据区。
        /// </summary>
        public Data_Space()
        {
            _int_blocks = new Dictionary<int, int[]>();
            _long_blocks = new Dictionary<int, long[]>();
            _bool_blocks = new Dictionary<int, bool[]>();
            _str_blocks = new Dictionary<int, string[]>();
            _notes = new Dictionary<int, string>();
        }

        /// <summary>
        /// 注册 int 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Int(int id, int length, string note)
        {
            Add_Block<int>(id, length, note, _int_blocks);
        }

        /// <summary>
        /// 注册 long 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Long(int id, int length, string note)
        {
            Add_Block<long>(id, length, note, _long_blocks);
        }

        /// <summary>
        /// 注册 bool 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Bool(int id, int length, string note)
        {
            Add_Block<bool>(id, length, note, _bool_blocks);
        }

        /// <summary>
        /// 注册 string 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Str(int id, int length, string note)
        {
            Add_Block<string>(id, length, note, _str_blocks);
        }

        /// <summary>
        /// 取 int 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<int> Get_Int(int id)
        {
            return Get_Block<int>(id, _int_blocks).AsSpan();
        }

        /// <summary>
        /// 取 long 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<long> Get_Long(int id)
        {
            return Get_Block<long>(id, _long_blocks).AsSpan();
        }

        /// <summary>
        /// 取 bool 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<bool> Get_Bool(int id)
        {
            return Get_Block<bool>(id, _bool_blocks).AsSpan();
        }

        /// <summary>
        /// 取 string 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<string> Get_Str(int id)
        {
            return Get_Block<string>(id, _str_blocks).AsSpan();
        }

        /// <summary>
        /// 取 int 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<int> Get_Int_Read(int id)
        {
            return new ReadOnlySpan<int>(Get_Block<int>(id, _int_blocks));
        }

        /// <summary>
        /// 取 long 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<long> Get_Long_Read(int id)
        {
            return new ReadOnlySpan<long>(Get_Block<long>(id, _long_blocks));
        }

        /// <summary>
        /// 取 bool 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<bool> Get_Bool_Read(int id)
        {
            return new ReadOnlySpan<bool>(Get_Block<bool>(id, _bool_blocks));
        }

        /// <summary>
        /// 取 string 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<string> Get_Str_Read(int id)
        {
            return new ReadOnlySpan<string>(Get_Block<string>(id, _str_blocks));
        }

        /// <summary>
        /// 释放块——块可能跨单元共享，故由调用方显式释放，不随单元生命周期回收。
        /// </summary>
        /// <param name="id">块 ID。</param>
        public void Release_Block(int id)
        {
            if (_notes.Remove(id) == false)
            {
                throw new KeyNotFoundException("块 ID 未注册，无法释放：" + id.ToString());
            }
            _int_blocks.Remove(id);
            _long_blocks.Remove(id);
            _bool_blocks.Remove(id);
            _str_blocks.Remove(id);
        }

        /// <summary>
        /// 台账查询——四段（Int / Long / Bool / Str），段落顺序固定，段内按块 ID 升序。
        /// </summary>
        /// <returns>规范化串。</returns>
        public string Get_Space_Info()
        {
            StringBuilder builder = new StringBuilder();
            Append_Section<int>(builder, "Int", _int_blocks);
            Append_Section<long>(builder, "Long", _long_blocks);
            Append_Section<bool>(builder, "Bool", _bool_blocks);
            Append_Section<string>(builder, "Str", _str_blocks);
            return builder.ToString();
        }

        /// <summary>
        /// 注册块——四类共用，承担 ID 查重与入参校验。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="id">块 ID。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释。</param>
        /// <param name="blocks">目标类型块表。</param>
        private void Add_Block<T>(int id, int length, string note, Dictionary<int, T[]> blocks)
        {
            if (_notes.ContainsKey(id) == true)
            {
                throw new ArgumentException("块 ID 已被占用：" + id.ToString(), "id");
            }
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException("length", "块长度必须为正：" + length.ToString());
            }
            if (note == null)
            {
                throw new ArgumentNullException("note", "块注释必填——它是台账的 Value");
            }
            _notes.Add(id, note);
            blocks.Add(id, new T[length]);
        }

        /// <summary>
        /// 按 ID 取块数组——未注册即抛异常（越界属编码错误，不返回错误码）。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="id">块 ID。</param>
        /// <param name="blocks">目标类型块表。</param>
        /// <returns>块数组本体。</returns>
        private T[] Get_Block<T>(int id, Dictionary<int, T[]> blocks)
        {
            T[]? found = null;
            if (blocks.TryGetValue(id, out found) == false || found == null)
            {
                throw new KeyNotFoundException("块 ID 未注册：" + id.ToString());
            }
            return found;
        }

        /// <summary>
        /// 输出一个类型段——空集合也输出段落头。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="section_name">段落名（= 类型名）。</param>
        /// <param name="blocks">目标类型块表。</param>
        private void Append_Section<T>(StringBuilder builder, string section_name, Dictionary<int, T[]> blocks)
        {
            builder.Append("————");
            builder.Append(section_name);
            builder.Append("——————\n");
            List<int> keys = new List<int>(blocks.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                builder.Append(keys[i].ToString());
                builder.Append("：");
                builder.Append(_notes[keys[i]]);
                builder.Append("\n");
            }
        }
    }
}
