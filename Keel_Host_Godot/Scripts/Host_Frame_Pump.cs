namespace Keel_Host_Godot
{
    /// <summary>
    /// 帧泵——把宿主真实帧时间换算成逻辑帧数，由宿主逐帧推入帧池。
    /// 固定步长 16 ms；慢帧不跳帧：累积时间继续补推，单次最多补 8 帧，余量留到下一次。
    /// </summary>
    public sealed class Host_Frame_Pump
    {
        /// <summary>
        /// 逻辑固定步长（毫秒）——与内核 Step_Ms 同值。
        /// </summary>
        private const int Step_Ms = 16;

        /// <summary>
        /// 单次调用最多补推的帧数——防一次卡顿把整池补跑穿。
        /// </summary>
        private const int Max_Frames_Per_Call = 8;

        /// <summary>
        /// 尚未消化的累积时间（毫秒）。
        /// </summary>
        private double _accumulator_ms;

        /// <summary>
        /// 是否已停止——停止后不再产出帧。
        /// </summary>
        private bool _stopped;

        /// <summary>
        /// 停止帧泵——关闭宿主前必须先停泵，否则内核 Dispose 会一直等池不空。
        /// </summary>
        public void Stop()
        {
            _stopped = true;
        }

        /// <summary>
        /// 消化一段宿主帧时间，返回本次应当推入的逻辑帧数。
        /// </summary>
        /// <param name="delta_seconds">宿主帧间隔（秒）。</param>
        /// <returns>本次可推的帧数（0 表示不足一步）。</returns>
        public int Consume(double delta_seconds)
        {
            if (_stopped == true)
            {
                return 0;
            }
            if (delta_seconds > 0.0)
            {
                _accumulator_ms = _accumulator_ms + delta_seconds * 1000.0;
            }
            int frames = 0;
            while (_accumulator_ms >= Step_Ms && frames < Max_Frames_Per_Call)
            {
                _accumulator_ms = _accumulator_ms - Step_Ms;
                frames = frames + 1;
            }
            return frames;
        }
    }
}
