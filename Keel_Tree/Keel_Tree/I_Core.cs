using System;

namespace Keel_Tree
{
    /// <summary>
    /// 内核契约——启停 / 帧注入 / 状态查询 / 数据区入口 / cats 注册。
    /// 内核不知道时间、不知道暂停、不知道倍速：池内有帧就执行，无帧就等待。
    /// </summary>
    public interface I_Core : IDisposable
    {
        /// <summary>
        /// 启动内核线程。
        /// </summary>
        /// <param name="seed">随机数种子（必须注入；空串 / null 统一映射为固定种子串 unset——内核不自造随机、不读时钟）。</param>
        /// <returns>启动结果。</returns>
        Core_Start_Result Start(string seed);

        /// <summary>
        /// 内核运行状态。
        /// </summary>
        Core_State Core_State
        {
            get;
        }

        /// <summary>
        /// 数据区入口——宿主装配期注册块使用；Unit 取数一律经 <see cref="Frame_Span.Data"/>。
        /// </summary>
        I_Data_Space Data
        {
            get;
        }

        /// <summary>
        /// 事实帧号——取自池内游标，起点 -1（尚未执行任何帧）。
        /// </summary>
        int Frame_Index
        {
            get;
        }

        /// <summary>
        /// 待执行帧数（= 池长度 − 游标 − 1）。
        /// </summary>
        int Pending_Count
        {
            get;
        }

        /// <summary>
        /// 内存水位报警阈值（帧数）。
        /// </summary>
        int Pool_Watermark
        {
            get;
        }

        /// <summary>
        /// 注入单帧指令集。
        /// </summary>
        /// <param name="row">本帧指令集；空帧写 default。</param>
        /// <returns>注入结果。</returns>
        Push_Result Push_Frame(Frame_Row row);

        /// <summary>
        /// 批量注入帧（整体成功 / 整体失败）。
        /// </summary>
        /// <param name="rows">帧数组；null 即抛异常。</param>
        /// <returns>注入结果。</returns>
        Push_Result Push_Frames(Frame_Row[] rows);

        /// <summary>
        /// 注册 cats 单元——装配期（内核未启动）注册立即生效；运行期注册在帧末 End 阶段生效。
        /// </summary>
        /// <param name="unit">cats 单元；null 即抛异常。</param>
        /// <returns>单元句柄，注销时使用。</returns>
        Tick_Handle Register_Cats(I_Cats_Unit unit);

        /// <summary>
        /// 按句柄注销单元（cats / dogs / state）。
        /// </summary>
        /// <param name="handle">单元句柄。</param>
        /// <returns>句柄存在并已排入注销队列返回 true；句柄无效或已注销返回 false。</returns>
        bool Unregister(Tick_Handle handle);

        /// <summary>
        /// 重要参数快照——单段 Core，七字段固定顺序。
        /// </summary>
        /// <returns>规范化串（段落头 + 全角冒号条目）。</returns>
        string Get_Core_Info();
    }
}
