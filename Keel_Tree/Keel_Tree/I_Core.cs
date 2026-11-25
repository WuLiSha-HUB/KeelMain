using System;

namespace Keel_Tree
{
    /// <summary>
    /// 内核契约——启停 / 帧注入 / 状态查询 / 数据区入口 / 四类单元注册与控制面。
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
        /// 内核日志出口——全部内核日志经此发出，是内核唯一的日志入口与出口。
        /// 时间戳由实现方在入口处生成；日志落盘与观测通道对调用方不可见。
        /// </summary>
        I_Log Log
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
        /// 注册 dogs 单元——装配期（内核未启动）注册立即生效；运行期注册在帧末 End 阶段生效。
        /// </summary>
        /// <param name="unit">dogs 单元；null 即抛异常。</param>
        /// <returns>单元句柄，注销时使用。</returns>
        Tick_Handle Register_Dogs(I_Dogs_Unit unit);

        /// <summary>
        /// 设当前 state 单元——单层替换：本帧仍完整执行旧态、帧末换人、下一帧新态接管。
        /// state 无注销入口，替换即退出。
        /// </summary>
        /// <param name="unit">state 单元；null 返回 Control_Fail_Invalid。</param>
        /// <returns>控制面结果。</returns>
        Control_Result State_Set(I_State_Unit unit);

        /// <summary>
        /// 压入 modal 单元——本帧仍执行旧栈顶、帧末压入、下一帧新栈顶接管。
        /// </summary>
        /// <param name="unit">modal 单元；null 返回 Control_Fail_Invalid。</param>
        /// <returns>控制面结果。</returns>
        Control_Result Modal_Push(I_Modal_Unit unit);

        /// <summary>
        /// 弹出 modal 栈顶——只允许弹栈顶；本帧仍执行栈顶、帧末弹出。
        /// </summary>
        /// <returns>栈空返回 Control_Fail_Empty；否则返回 Control_OK。</returns>
        Control_Result Modal_Pop();

        /// <summary>
        /// 登记命令处理者——按系统段（<see cref="Frame_Slot.Op"/> 的高 16 位）唯一。
        /// 只允许装配期（内核未启动）登记：派发是帧内第 1 段，派发表在帧内必须恒定。
        /// </summary>
        /// <param name="handler">命令处理者；null 返回 Control_Fail_Invalid。</param>
        /// <returns>控制面结果；系统段已被登记返回 Control_Fail_Duplicate。</returns>
        Control_Result Register_Command(I_Command_Handler handler);

        /// <summary>
        /// 按句柄注销单元——适用于 cats / dogs 两类。
        /// modal 只允许经 <see cref="Modal_Pop"/> 出栈，state 靠 <see cref="State_Set"/> 替换。
        /// </summary>
        /// <param name="handle">单元句柄。</param>
        /// <returns>句柄存在并已排入注销队列返回 true；句柄无效或已注销返回 false。</returns>
        bool Unregister(Tick_Handle handle);

        /// <summary>
        /// 重要参数快照——单段 Core，七字段固定顺序。
        /// </summary>
        /// <returns>规范化串（段落头 + 全角冒号条目）。</returns>
        string Get_Core_Info();

        /// <summary>
        /// 画面帧——最近一次调度结束时全体已注册单元的 View 组合，内核唯一的对外输出。
        /// 内核只聚合不解析；解析、编排与渲染全在宿主。顺序固定：Frame 头 → state → modal（自底向顶）→ dogs → cats。
        /// </summary>
        /// <returns>规范化串；尚无单元或尚未执行过帧时只有 Frame 头段。</returns>
        string Get_Frame_View();

        /// <summary>
        /// 内核探针账本——探针指令在本帧结束后的取值记录，按发生顺序排列。
        /// 上限内的记录全保留；超限时丢弃最早条目（永远保留最后一批）。
        /// </summary>
        /// <returns>规范化串：Probe 头 + 逐条「#标签：种类」与取值全文。</returns>
        string Get_Probe_Log();

        /// <summary>
        /// 清空内核探针账本——多次测试复用同一实例时使用。
        /// </summary>
        void Clear_Probe_Log();
    }
}
