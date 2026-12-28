using System;

namespace Keel_Main
{
    /// <summary>
    /// 组类型——静态形状集 + 逐帧轨迹 + 生命周期参数；装配期注入、只读、不进快照（静态层）。
    /// 形状集 = 球集（半径 + 每帧绝对局部坐标）+ 胶囊关系表（球号对，几何派生）。
    /// </summary>
    public sealed class K3D_Group_Type
    {
        /// <summary>
        /// 组键——包内的唯一名（小写点分），创建组实体时按它查组类型。
        /// </summary>
        public string Group_Key
        {
            get;
        }

        /// <summary>
        /// 组类别——body / weapon 一类，筛查用（判定层不按类别过滤）。
        /// </summary>
        public string Kind
        {
            get;
        }

        /// <summary>
        /// 体积碰撞标志（= 不可重叠 · 沿用旧名）——双方组同为 true 时属体积碰撞组 · 进位置修正 + 动量交换。
        /// </summary>
        public bool Volume_Collide
        {
            get;
        }

        /// <summary>
        /// 碰撞即毁标志——true = 碰撞结算后立即销毁；false = 固定播完。
        /// </summary>
        public bool Collide_Destroy
        {
            get;
        }

        /// <summary>
        /// 帧数——轨迹的总帧数（须 ≥ 1）。
        /// </summary>
        public int Frame_Count
        {
            get;
        }

        /// <summary>
        /// 循环标志——true = 播完回到第 0 帧；false = 一次性播完即销毁。
        /// </summary>
        public bool Loop
        {
            get;
        }

        /// <summary>
        /// 活跃帧区间起点（含）——碰撞判定只在该区间内进行。
        /// </summary>
        public int Active_Start_Frame
        {
            get;
        }

        /// <summary>
        /// 活跃帧区间终点（含）。
        /// </summary>
        public int Active_End_Frame
        {
            get;
        }

        /// <summary>
        /// 球数——球半径表长度。
        /// </summary>
        public int Ball_Count
        {
            get
            {
                return Ball_Radii.Length;
            }
        }

        /// <summary>
        /// 球半径表——每球一个半径（千分位定点，须 ≥ 0）；胶囊两端须同径。
        /// </summary>
        public long[] Ball_Radii
        {
            get;
        }

        /// <summary>
        /// 每球每帧局部位置——展平数组，下标 = (帧号 × 球数 + 球号) × 3 + 轴号（0 = X / 1 = Y / 2 = Z）；
        /// 存绝对坐标不存增量，千分位定点。
        /// </summary>
        public long[] Ball_Local_Positions
        {
            get;
        }

        /// <summary>
        /// 胶囊关系表——球号对（两端同径约束在构造期校验）。
        /// </summary>
        public K3D_Capsule_Def[] Capsules
        {
            get;
        }
        /// <summary>
        /// 全帧上界半径——所有帧所有球「局部位置 L1 模长 + 球半径」的最大值（派生值 · 构造期算一次 · 不进块）。
        /// </summary>
        public long Bound_Radius
        {
            get;
        }
        /// <summary>
        /// 质量——千分位定点；0 = 不可推动（不可推动体），负值在构造期拒装。
        /// </summary>
        public long Mass
        {
            get;
        }

        /// <summary>
        /// 构造组类型——形状集与生命周期参数的装配期校验，非法即抛异常拒装。
        /// </summary>
        /// <param name="group_key">组键；空即抛异常。</param>
        /// <param name="kind">组类别；null 即抛异常。</param>
        /// <param name="volume_collide">体积碰撞标志。</param>
        /// <param name="collide_destroy">碰撞即毁标志。</param>
        /// <param name="frame_count">帧数（须 ≥ 1）。</param>
        /// <param name="loop">循环标志。</param>
        /// <param name="active_start_frame">活跃帧区间起点（含，须 ≥ 0）。</param>
        /// <param name="active_end_frame">活跃帧区间终点（含，须在区间内且小于帧数）。</param>
        /// <param name="ball_radii">球半径表（长度 = 球数，须 ≥ 1）。</param>
        /// <param name="ball_local_positions">每球每帧局部位置（长度 = 帧数 × 球数 × 3）。</param>
        /// <param name="capsules">胶囊关系表。</param>
        /// <param name="mass">质量（千分位定点 · 0 = 不可推动 · 负值拒）。</param>
        public K3D_Group_Type(
            string group_key,
            string kind,
            bool volume_collide,
            bool collide_destroy,
            int frame_count,
            bool loop,
            int active_start_frame,
            int active_end_frame,
            long[] ball_radii,
            long[] ball_local_positions,
            K3D_Capsule_Def[] capsules,
            long mass)
        {
            if (string.IsNullOrEmpty(group_key) == true)
            {
                throw new ArgumentNullException("group_key", "组键不可为空");
            }
            if (kind == null)
            {
                throw new ArgumentNullException("kind", "组类别不可为 null");
            }
            if (frame_count < 1)
            {
                throw new ArgumentOutOfRangeException("frame_count", "帧数须 ≥ 1 ｜ key=" + group_key);
            }
            if (active_start_frame < 0)
            {
                throw new ArgumentOutOfRangeException("active_start_frame", "活跃帧起点不可为负 ｜ key=" + group_key);
            }
            if (active_end_frame < active_start_frame)
            {
                throw new ArgumentOutOfRangeException("active_end_frame", "活跃帧终点先于起点 ｜ key=" + group_key);
            }
            if (active_end_frame >= frame_count)
            {
                throw new ArgumentOutOfRangeException("active_end_frame", "活跃帧终点越界 ｜ key=" + group_key);
            }
            if (ball_radii == null)
            {
                throw new ArgumentNullException("ball_radii", "球半径表不可为 null ｜ key=" + group_key);
            }
            if (ball_radii.Length < 1)
            {
                throw new ArgumentException("球数须 ≥ 1 ｜ key=" + group_key, "ball_radii");
            }
            for (int i = 0; i < ball_radii.Length; i = i + 1)
            {
                if (ball_radii[i] < 0)
                {
                    throw new ArgumentOutOfRangeException("ball_radii", "球半径不可为负 ｜ key=" + group_key + " ｜ ball=" + i.ToString());
                }
            }
            if (ball_local_positions == null)
            {
                throw new ArgumentNullException("ball_local_positions", "局部位置数组不可为 null ｜ key=" + group_key);
            }
            int expected = frame_count * ball_radii.Length * 3;
            if (ball_local_positions.Length != expected)
            {
                throw new ArgumentException(
                    "局部位置数组长度不符 ｜ key=" + group_key + " ｜ 期望=" + expected.ToString() + " ｜ 实际=" + ball_local_positions.Length.ToString(),
                    "ball_local_positions");
            }
            if (capsules == null)
            {
                throw new ArgumentNullException("capsules", "胶囊关系表不可为 null ｜ key=" + group_key);
            }
            for (int i = 0; i < capsules.Length; i = i + 1)
            {
                K3D_Capsule_Def def = capsules[i];
                if (def.Ball_A >= ball_radii.Length || def.Ball_B >= ball_radii.Length)
                {
                    throw new ArgumentException("胶囊球号越界 ｜ key=" + group_key + " ｜ index=" + i.ToString(), "capsules");
                }
                if (ball_radii[def.Ball_A] != ball_radii[def.Ball_B])
                {
                    throw new ArgumentException("胶囊两球须同径 ｜ key=" + group_key + " ｜ index=" + i.ToString(), "capsules");
                }
            }
            if (mass < 0)
            {
                throw new ArgumentOutOfRangeException("mass", "质量不可为负 ｜ key=" + group_key);
            }
            Int128 bound = 0;
            for (int f = 0; f < frame_count; f = f + 1)
            {
                for (int b = 0; b < ball_radii.Length; b = b + 1)
                {
                    int pos = (f * ball_radii.Length + b) * 3;
                    Int128 lx = ball_local_positions[pos];
                    Int128 ly = ball_local_positions[pos + 1];
                    Int128 lz = ball_local_positions[pos + 2];
                    if (lx < 0)
                    {
                        lx = -lx;
                    }
                    if (ly < 0)
                    {
                        ly = -ly;
                    }
                    if (lz < 0)
                    {
                        lz = -lz;
                    }
                    Int128 reach = lx + ly + lz + ball_radii[b];
                    if (reach > bound)
                    {
                        bound = reach;
                    }
                }
            }
            Bound_Radius = (long)bound;
            Group_Key = group_key;
            Kind = kind;
            Volume_Collide = volume_collide;
            Mass = mass;
            Collide_Destroy = collide_destroy;
            Frame_Count = frame_count;
            Loop = loop;
            Active_Start_Frame = active_start_frame;
            Active_End_Frame = active_end_frame;
            Ball_Radii = ball_radii;
            Ball_Local_Positions = ball_local_positions;
            Capsules = capsules;
        }
    }
}
