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
        /// 攻击摆动起始角度（度）——轨迹相对角色原点的角度偏移口子（0 = 从角色右侧起 · 180° 扫到左侧）；跟角色朝向时在此叠加朝向角度并重生成轨迹表。
        /// </summary>
        public const int Attack_Swing_Start_Degree = 0;

        /// <summary>
        /// 攻击摆动轨迹——30 帧 × 2 球 × 3 坐标（千分位定点）· 每帧角度 = Attack_Swing_Start_Degree + 180 × i / 29：
        /// 自角色右侧（-Y）经正前方（+X）扫到左侧（+Y）· 水平面绕竖直 Z 轴 · z 恒 0。
        /// 近端距角色原点 800（超过 600 = 双方半径和 · 不与角色胶囊相碰）· 远端 1800 · 两球同径（Ball_Radius）。
        /// 表由外部一次性生成（Keel 禁运行时三角函数）；改角度口径须重生成。
        /// </summary>
        public static readonly long[] Attack_Swing_Positions = new long[180]
        {
            0, -800, 0, 0, -1800, 0,
            86, -795, 0, 194, -1789, 0,
            171, -781, 0, 386, -1757, 0,
            255, -758, 0, 574, -1705, 0,
            335, -726, 0, 755, -1633, 0,
            412, -685, 0, 927, -1542, 0,
            484, -636, 0, 1089, -1432, 0,
            550, -580, 0, 1237, -1306, 0,
            609, -517, 0, 1371, -1165, 0,
            662, -448, 0, 1489, -1010, 0,
            706, -374, 0, 1590, -843, 0,
            743, -296, 0, 1672, -666, 0,
            770, -214, 0, 1734, -481, 0,
            789, -129, 0, 1776, -291, 0,
            798, -43, 0, 1797, -97, 0,
            798, 43, 0, 1797, 97, 0,
            789, 129, 0, 1776, 291, 0,
            770, 214, 0, 1734, 481, 0,
            743, 296, 0, 1672, 666, 0,
            706, 374, 0, 1590, 843, 0,
            662, 448, 0, 1489, 1010, 0,
            609, 517, 0, 1371, 1165, 0,
            550, 580, 0, 1237, 1306, 0,
            484, 636, 0, 1089, 1432, 0,
            412, 685, 0, 927, 1542, 0,
            335, 726, 0, 755, 1633, 0,
            255, 758, 0, 574, 1705, 0,
            171, 781, 0, 386, 1757, 0,
            86, 795, 0, 194, 1789, 0,
            0, 800, 0, 0, 1800, 0,
        };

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
        /// 角色质量（千分位定点）——50 kg。
        /// </summary>
        public const long Hero_Mass = 50000;

        /// <summary>
        /// 角色额定功率（功率受限项的输入功率）——终端速度 5000 千分位/秒（5 格/s · 50 kg · μ 0.7 · g 9.806）。
        /// </summary>
        public const long Hero_Power = 1716050000;

        /// <summary>
        /// 角色最大出力——a_max = Max_Force × 1000 / Mass = 16000 千分位/秒²（16 格/s²）。
        /// </summary>
        public const long Hero_Max_Force = 800000;

        /// <summary>
        /// 角色行走阻力系数 μ（千分比）——700 = 0.7（最大静摩擦 1.05）。
        /// </summary>
        public const long Hero_Friction_Mu = 700;

        /// <summary>
        /// 靶子质量（千分位定点）——20 kg。
        /// </summary>
        public const long Target_Mass = 20000;

        /// <summary>
        /// 靶子行走阻力系数 μ（千分比）——被推后自然停下（与角色同值）。
        /// </summary>
        public const long Target_Friction_Mu = 700;

        /// <summary>
        /// 靶子被命中时注入的动量（千分位定点）——沿碰撞法线注入（K174）：
        /// Δv = J × 1000 / Mass = 60000 × 1000 / 20000 = 3000 千分位/秒（3 格/秒）。
        /// </summary>
        public const long Target_Hit_Impulse = 60000;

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
        /// 构造实体模板表——hero / target 两条（实体服务按它建实体 · 通行能力 walk · 半径 / 高度与胶囊组类型同值）。
        /// </summary>
        /// <returns>模板表。</returns>
        public static KE_Entity_Template[] Build_Entity_Templates()
        {
            KE_Entity_Template[] templates = new KE_Entity_Template[2];
            templates[0] = new KE_Entity_Template(Group_Hero, TG_Dogs_Entity.Key, Ball_Radius, "walk", 1000);
            templates[1] = new KE_Entity_Template(Group_Target, TG_Dogs_Entity.Key, Target_Radius, "walk", 0);
            return templates;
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
                true,
                false,
                1,
                true,
                0,
                0,
                radii,
                positions,
                capsules,
                Hero_Mass,
                Hero_Power,
                Hero_Max_Force,
                Hero_Friction_Mu);
        }

        /// <summary>
        /// 攻击组类型——摆动胶囊（自角色右侧经正前方扫到左侧 · 轨迹表 Attack_Swing_Positions · 两球同径 + 胶囊关系 · 帧数 = 攻击帧数 · 一次性 · 碰撞即毁）。
        /// </summary>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Build_Attack_Type()
        {
            int frame_count = TG_Act_Hero_Machine.Attack_Frames;
            long[] radii = new long[2];
            radii[0] = Ball_Radius;
            radii[1] = Ball_Radius;
            long[] positions = new long[frame_count * 2 * 3];
            if (Attack_Swing_Positions.Length != positions.Length)
            {
                throw new InvalidOperationException("攻击摆动轨迹表长度与攻击帧数不符");
            }
            Array.Copy(Attack_Swing_Positions, positions, positions.Length);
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
            return new K3D_Group_Type(Group_Target, "target", true, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), Target_Mass, 0, 0, Target_Friction_Mu);
        }
    }
}
