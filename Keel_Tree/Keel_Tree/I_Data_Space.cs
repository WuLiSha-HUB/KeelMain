using System;

namespace Keel_Tree
{
    /// <summary>
    /// 数据区契约——按名分配定长块的内存池 + 台账输出。四类数据类型同形。
    /// 不是数据库：不持久化、不查询、不索引。
    /// </summary>
    public interface I_Data_Space
    {
        /// <summary>
        /// 注册 int 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一，登记表见 docs/data-blocks.md）。</param>
        /// <param name="length">块长度（定长，创建后不可变）。</param>
        /// <param name="note">块注释（必填——它是台账的 Value）。</param>
        void Add_Block_Int(int id, int length, string note);

        /// <summary>
        /// 注册 long 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一，登记表见 docs/data-blocks.md）。</param>
        /// <param name="length">块长度（定长，创建后不可变）。</param>
        /// <param name="note">块注释（必填——它是台账的 Value）。</param>
        void Add_Block_Long(int id, int length, string note);

        /// <summary>
        /// 注册 bool 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一，登记表见 docs/data-blocks.md）。</param>
        /// <param name="length">块长度（定长，创建后不可变）。</param>
        /// <param name="note">块注释（必填——它是台账的 Value）。</param>
        void Add_Block_Bool(int id, int length, string note);

        /// <summary>
        /// 注册 string 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一，登记表见 docs/data-blocks.md）。</param>
        /// <param name="length">块长度（定长，创建后不可变）。</param>
        /// <param name="note">块注释（必填——它是台账的 Value）。</param>
        void Add_Block_Str(int id, int length, string note);

        /// <summary>
        /// 取 int 块（读写）——拥有者使用。每帧每块只应取一次。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图；越界或未注册即抛异常。</returns>
        Span<int> Get_Int(int id);

        /// <summary>
        /// 取 long 块（读写）——拥有者使用。每帧每块只应取一次。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图；越界或未注册即抛异常。</returns>
        Span<long> Get_Long(int id);

        /// <summary>
        /// 取 bool 块（读写）——拥有者使用。每帧每块只应取一次。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图；越界或未注册即抛异常。</returns>
        Span<bool> Get_Bool(int id);

        /// <summary>
        /// 取 string 块（读写）——拥有者使用。每帧每块只应取一次。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图；越界或未注册即抛异常。</returns>
        Span<string> Get_Str(int id);

        /// <summary>
        /// 取 int 块（只读）——消费者使用时读共享块。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图；越界或未注册即抛异常。</returns>
        ReadOnlySpan<int> Get_Int_Read(int id);

        /// <summary>
        /// 取 long 块（只读）——消费者使用时读共享块。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图；越界或未注册即抛异常。</returns>
        ReadOnlySpan<long> Get_Long_Read(int id);

        /// <summary>
        /// 取 bool 块（只读）——消费者使用时读共享块。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图；越界或未注册即抛异常。</returns>
        ReadOnlySpan<bool> Get_Bool_Read(int id);

        /// <summary>
        /// 取 string 块（只读）——消费者使用时读共享块。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图；越界或未注册即抛异常。</returns>
        ReadOnlySpan<string> Get_Str_Read(int id);

        /// <summary>
        /// 释放块——显式调用，不随单元 Dispose 自动释放（块可能跨单元共享）。
        /// </summary>
        /// <param name="id">块 ID；未注册即抛异常。</param>
        void Release_Block(int id);

        /// <summary>
        /// 台账查询——四段（Int / Long / Bool / Str），Key = 块 ID，Value = 注册注释。
        /// </summary>
        /// <returns>规范化串（段落头 + 全角冒号条目）。</returns>
        string Get_Space_Info();

        /// <summary>
        /// 整区打包——全部已注册块的值按固定顺序落成文本（段内按块 ID 升序）。
        /// 仅供外部使用（存档 / 回放落盘），内核自身不消费；只在 Core_State = Stopped 时允许。
        /// </summary>
        /// <returns>规范化串：Pack 头段（协议 / 块数）+ 四类数据段。</returns>
        string Get_Pack();

        /// <summary>
        /// 整区恢复——按打包头校验协议与块清单，全过才整体写入；任一门禁不过即整体不写入。
        /// 仅供外部使用；只在 Core_State = Stopped 时允许，其余状态抛异常。
        /// </summary>
        /// <param name="pack">打包串（<see cref="Get_Pack"/> 的产物）。</param>
        /// <returns>门禁结论；失败时经 Trace 出声列明细。</returns>
        Unpack_Result Set_Unpack(string pack);
    }
}
