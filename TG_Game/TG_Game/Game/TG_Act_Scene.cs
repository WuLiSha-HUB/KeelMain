using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D ACT 测试态的场景静态表——一个包（tg.act）装三个组类型：角色胶囊 · 攻击胶囊 · 靶子。
    /// 形状数值与帧数全是占位（首期最小场景）· 静态配置 · 不进快照。
    /// </summary>
    public static class TG_Act_Scene
    {
        /// <summary>
        /// 包键——3D 判定包表的包内唯一名。
        /// </summary>
        public const string Pack_Key = "tg.act";

        /// <summary>
        /// 组键：角色胶囊（角色本身的碰撞体）。
        /// </summary>
        public const string Group_Hero = "hero";

        /// <summary>
        /// 组键：攻击胶囊（攻击时临时创建 · 攻击帧数内有效 · 碰撞即毁）。
        /// </summary>
        public const string Group_Attack = "attack";

        /// <summary>
        /// 组键：靶子（静止球）。
        /// </summary>
        public const string Group_Target = "target";

        /// <summary>
        /// 角色初始原点 X（千分位定点）——内圈平地（山地之外）。
        /// </summary>
        public const long Hero_Start_X = 3000;

        /// <summary>
        /// 角色初始原点 Y（千分位定点）。
        /// </summary>
        public const long Hero_Start_Y = 3000;

        /// <summary>
        /// 角色初始原点 Z（千分位定点）——贴地由物理推进拉到地面。
        /// </summary>
        public const long Hero_Start_Z = 0;

        /// <summary>
        /// 靶子世界原点 X（千分位定点）= 角色初始 X + 1500，落在攻击胶囊（800..1800）覆盖之内。
        /// </summary>
        public const long Target_Origin_X = 4500;

        /// <summary>
        /// 靶子世界原点 Y（千分位定点）——与角色初始 Y 同行。
        /// </summary>
        public const long Target_Origin_Y = 3000;

        /// <summary>
        /// 攻击胶囊近端 X（千分位定点）——距角色胶囊轴 800（> 600 = 双方半径和），不与角色胶囊相碰。
        /// </summary>
        public const long Attack_Near_X = 800;

        /// <summary>
        /// 攻击胶囊远端 X（千分位定点）。
        /// </summary>
        public const long Attack_Far_X = 1800;

        /// <summary>
        /// 占位球半径（千分位定点）。
        /// </summary>
        public const long Ball_Radius = 300;

        /// <summary>
        /// 占位靶子半径（千分位定点）。
        /// </summary>
        public const long Target_Radius = 500;

        /// <summary>
        /// 测试场景地图文件名——仓库 Data/ 下的 16×16 测试图（外圈墙 · 中心山 · 格距 1000）；由宿主经 I_Runtime.Load_Map 装载。
        /// </summary>
        public const string Map_File_Name = "map_act.bin";

        /// <summary>
        /// 路径前瞻距离（千分位定点）——轴输入折算的路径点落在前方这么远（须大于 Bound_Radius 1300）。
        /// </summary>
        public const long Path_Lookahead = 10000;

        /// <summary>
        /// 角色额定功率（能量池模型的输入功率）——终端速度 5000 千分位/秒（= 旧 80 千分位/帧）。
        /// </summary>
        public const long Hero_Power = 1000000000;

        /// <summary>
        /// 角色最大出力——a_max = Max_Force × 1000 / Mass = 600000（0.6 g）。
        /// </summary>
        public const long Hero_Max_Force = 600000;

        /// <summary>
        /// 角色行走阻力系数 μ（千分比）——200 = 0.2（最大静摩擦 0.3）。
        /// </summary>
        public const long Hero_Friction_Mu = 200;

        /// <summary>
        /// 角色制动增益（1/秒）。
        /// </summary>
        public const long Hero_Brake_Gain = 1000;

        /// <summary>
        /// 角色到达速度阈值（千分位定点）。
        /// </summary>
        public const long Hero_Stop_Speed = 1000;

        /// <summary>
        /// 靶子初始生命（占位）。
        /// </summary>
        public const int Target_Hp_Max = 3;

        /// <summary>
        /// 命中顿帧帧数（占位）——命中后冻结的帧数。
        /// </summary>
        public const int Hit_Stop_Frames = 3;

        /// <summary>
        /// 构造场景包表——单包装三个组类型（角色 / 攻击 / 靶子）。
        /// </summary>
        /// <returns>包表。</returns>
        public static K3D_Pack[] Build_Packs()
        {
            K3D_Group_Type[] groups = new K3D_Group_Type[3];
            groups[0] = Build_Hero_Type();
            groups[1] = Build_Attack_Type();
            groups[2] = Build_Target_Type();
            K3D_Pack[] packs = new K3D_Pack[1];
            packs[0] = new K3D_Pack(Pack_Key, groups);
            return packs;
        }

        /// <summary>
        /// 角色组类型——竖直胶囊（两球同径 + 胶囊关系 · 单帧循环 · 不带槽位 Key）。
        /// </summary>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Build_Hero_Type()
        {
            long[] radii = new long[2];
            radii[0] = Ball_Radius;
            radii[1] = Ball_Radius;
            long[] positions = new long[6];
            positions[0] = 0;
            positions[1] = 0;
            positions[2] = 0;
            positions[3] = 0;
            positions[4] = 0;
            positions[5] = 1000;
            K3D_Capsule_Def[] capsules = new K3D_Capsule_Def[1];
            capsules[0] = new K3D_Capsule_Def(0, 1);
            return new K3D_Group_Type(
                Group_Hero,
                "body",
                false,
                false,
                1,
                true,
                0,
                0,
                radii,
                positions,
                capsules,
                1000,
                Hero_Power,
                Hero_Max_Force,
                Hero_Friction_Mu,
                Hero_Brake_Gain,
                Hero_Stop_Speed);
        }

        /// <summary>
        /// 攻击组类型——前伸 +X 的胶囊（近端 800 起 · 避开角色胶囊 · 两球同径 + 胶囊关系 · 帧数 = 攻击帧数 · 一次性 · 碰撞即毁）。
        /// </summary>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Build_Attack_Type()
        {
            int frame_count = TG_Act_Hero_Machine.Attack_Frames;
            long[] radii = new long[2];
            radii[0] = Ball_Radius;
            radii[1] = Ball_Radius;
            long[] positions = new long[frame_count * 2 * 3];
            for (int i = 0; i < frame_count; i = i + 1)
            {
                positions[i * 6] = Attack_Near_X;
                positions[i * 6 + 1] = 0;
                positions[i * 6 + 2] = 0;
                positions[i * 6 + 3] = Attack_Far_X;
                positions[i * 6 + 4] = 0;
                positions[i * 6 + 5] = 0;
            }
            K3D_Capsule_Def[] capsules = new K3D_Capsule_Def[1];
            capsules[0] = new K3D_Capsule_Def(0, 1);
            return new K3D_Group_Type(Group_Attack, "weapon", false, true, frame_count, false, 0, frame_count - 1, radii, positions, capsules, 0);
        }

        /// <summary>
        /// 靶子组类型——单个球（单帧循环 · 原点由装配层摆到靶位）。
        /// </summary>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Build_Target_Type()
        {
            long[] radii = new long[1];
            radii[0] = Target_Radius;
            long[] positions = new long[3];
            return new K3D_Group_Type(Group_Target, "target", false, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), 1000);
        }
    }
}
