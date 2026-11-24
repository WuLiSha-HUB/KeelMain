namespace Keel_Tree
{
    /// <summary>
    /// 命令处理者——按系统段接收本帧指令。
    /// 不是 Tick 单元：不参与帧内四段推进，只在 Dispatch 阶段被调用；
    /// 同一实例可以既实现本接口又实现某类 Tick 接口（两者是不同维度）。
    /// 处理者只做两件事：改数据区、入内核控制面——重计算留在它自己的 Tick 里。
    /// </summary>
    public interface I_Command_Handler
    {
        /// <summary>
        /// 负责的系统段——与 <see cref="Frame_Slot.Op"/> 的高 16 位对应（解码按算术右移）。
        /// 一个系统段只允许一个处理者；段内具体指令的分支由处理者自行解析。
        /// </summary>
        int System_Id
        {
            get;
        }

        /// <summary>
        /// 处理一条指令——帧内 Dispatch 阶段、由内核线程按槽序调用。
        /// 未用参数一律为 0，处理者不得假设未传参数携带任何语义。
        /// </summary>
        /// <param name="span">本帧入参：帧号 / 步长 / 指令集 / 数据区入口。</param>
        /// <param name="slot">本槽：发起者 / 指令编码 / 两个参数。</param>
        void Handle_Command(Frame_Span span, Frame_Slot slot);
    }
}
