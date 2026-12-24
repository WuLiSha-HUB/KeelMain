using System;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 烘焙包读取器——合法包解析、九个结果码逐码触发、字段往返一致。
    /// </summary>
    public sealed class K3D_Pack_Reader_Tests
    {
        /// <summary>
        /// 版本头——协议取当前程序集主次两段。
        /// </summary>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Collision_Pack\n";
        }

        /// <summary>
        /// 组装整包字节——头文本 + 二进制体拼接。
        /// </summary>
        private static byte[] Join(string header, byte[] body)
        {
            byte[] head_bytes = Encoding.UTF8.GetBytes(header);
            byte[] data = new byte[head_bytes.Length + body.Length];
            Array.Copy(head_bytes, 0, data, 0, head_bytes.Length);
            Array.Copy(body, 0, data, head_bytes.Length, body.Length);
            return data;
        }

        /// <summary>
        /// 写 16 位无符号整数（小端）。
        /// </summary>
        private static void Write_U16(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>
        /// 写 32 位有符号整数（小端）。
        /// </summary>
        private static void Write_I32(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
            data[offset + 2] = (byte)((value >> 16) & 0xFF);
            data[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// 合法两组的头文本——组 1 单帧两球一胶囊；组 2 两帧一球无胶囊。
        /// </summary>
        private static string Valid_Header()
        {
            return Head()
                + "#Pack\n"
                + "Name:pack.test\n"
                + "#Groups\n"
                + "Count:2\n"
                + "1:hero.body|body|false|false|1|true|0|0|2|1\n"
                + "2:swing.attack|weapon|true|true|2|false|0|1|1|0\n"
                + "#Binary\n";
        }

        /// <summary>
        /// 合法二进制体——组 1：半径 300/300 · 胶囊 (0,1) · 位置 6 值；组 2：半径 250 · 位置 6 值。
        /// </summary>
        private static byte[] Valid_Body()
        {
            byte[] body = new byte[64];
            Write_I32(body, 0, 300);
            Write_I32(body, 4, 300);
            Write_U16(body, 8, 0);
            Write_U16(body, 10, 1);
            Write_I32(body, 12, 0);
            Write_I32(body, 16, 0);
            Write_I32(body, 20, 0);
            Write_I32(body, 24, 0);
            Write_I32(body, 28, 0);
            Write_I32(body, 32, 1000);
            Write_I32(body, 36, 250);
            Write_I32(body, 40, 100);
            Write_I32(body, 44, 200);
            Write_I32(body, 48, 300);
            Write_I32(body, 52, 400);
            Write_I32(body, 56, 500);
            Write_I32(body, 60, 600);
            return body;
        }

        /// <summary>
        /// 合法包——字段逐项往返一致（包键 / 组键 / 类别 / 标志 / 帧数 / 半径 / 位置 / 胶囊）。
        /// </summary>
        [Fact]
        public void Read_Should_Parse_Valid_Pack()
        {
            byte[] data = Join(Valid_Header(), Valid_Body());
            K3D_Pack? pack;
            string error;
            K3D_Pack_Read_Result result = K3D_Pack_Reader.Read(data, out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_OK, result);
            Assert.Equal(string.Empty, error);
            Assert.NotNull(pack);
            Assert.Equal("pack.test", pack!.Pack_Key);
            Assert.Equal(2, pack.Group_Types.Length);
            K3D_Group_Type hero = pack.Group_Types[0];
            Assert.Equal("hero.body", hero.Group_Key);
            Assert.Equal("body", hero.Kind);
            Assert.False(hero.Volume_Collide);
            Assert.False(hero.Collide_Destroy);
            Assert.Equal(1, hero.Frame_Count);
            Assert.True(hero.Loop);
            Assert.Equal(0, hero.Active_Start_Frame);
            Assert.Equal(0, hero.Active_End_Frame);
            Assert.Equal(2, hero.Ball_Count);
            Assert.Equal(300L, hero.Ball_Radii[0]);
            Assert.Equal(300L, hero.Ball_Radii[1]);
            Assert.Equal(1000L, hero.Ball_Local_Positions[5]);
            Assert.Single(hero.Capsules);
            Assert.Equal(0, hero.Capsules[0].Ball_A);
            Assert.Equal(1, hero.Capsules[0].Ball_B);
            K3D_Group_Type attack = pack.Group_Types[1];
            Assert.Equal("swing.attack", attack.Group_Key);
            Assert.Equal("weapon", attack.Kind);
            Assert.True(attack.Volume_Collide);
            Assert.True(attack.Collide_Destroy);
            Assert.Equal(2, attack.Frame_Count);
            Assert.False(attack.Loop);
            Assert.Equal(1, attack.Active_End_Frame);
            Assert.Equal(1, attack.Ball_Count);
            Assert.Equal(250L, attack.Ball_Radii[0]);
            Assert.Equal(600L, attack.Ball_Local_Positions[5]);
            Assert.Empty(attack.Capsules);
        }

        /// <summary>
        /// 协议不符——头协议主版本与当前程序集不一致即拒。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Protocol_Mismatch()
        {
            string header = "#Keel\nProtocol:99.0\nKind:Collision_Pack\n#Pack\nName:pack.test\n#Binary\n";
            K3D_Pack? pack;
            string error;
            K3D_Pack_Read_Result result = K3D_Pack_Reader.Read(Join(header, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Protocol, result);
            Assert.Null(pack);
            Assert.Contains("协议不兼容", error);
        }

        /// <summary>
        /// 载体种类不符——Kind 不为 Collision_Pack 即拒。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Wrong_Kind()
        {
            string header = "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Map\n#Pack\nName:pack.test\n#Binary\n";
            K3D_Pack? pack;
            string error;
            K3D_Pack_Read_Result result = K3D_Pack_Reader.Read(Join(header, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Kind, result);
            Assert.Null(pack);
            Assert.Contains("载体种类不符", error);
        }

        /// <summary>
        /// 包头非法——缺 #Binary 标记；组序号不连续。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Bad_Header()
        {
            K3D_Pack? pack;
            string error;
            string no_binary = Head() + "#Pack\nName:pack.test\n#Groups\nCount:0\n";
            K3D_Pack_Read_Result no_marker = K3D_Pack_Reader.Read(Encoding.UTF8.GetBytes(no_binary), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Header, no_marker);
            Assert.Contains("缺少二进制段标记", error);
            Assert.Null(pack);
            string bad_serial = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n2:hero.body|body|false|false|1|true|0|0|2|1\n#Binary\n";
            K3D_Pack_Read_Result serial_result = K3D_Pack_Reader.Read(Join(bad_serial, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Header, serial_result);
            Assert.Contains("组序号必须从 1 连续", error);
        }

        /// <summary>
        /// 组表非法——Count 与行数不符；行列数不符。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Bad_Groups()
        {
            K3D_Pack? pack;
            string error;
            string count_mismatch = Head() + "#Pack\nName:pack.test\n#Groups\nCount:3\n1:hero.body|body|false|false|1|true|0|0|2|1\n#Binary\n";
            K3D_Pack_Read_Result count_result = K3D_Pack_Reader.Read(Join(count_mismatch, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Groups, count_result);
            Assert.Contains("Count 与组表行数不符", error);
            string bad_cells = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n1:hero.body|body|false|false|1|true|0|0|2\n#Binary\n";
            K3D_Pack_Read_Result cells_result = K3D_Pack_Reader.Read(Join(bad_cells, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Groups, cells_result);
            Assert.Contains("组表行应为十段", error);
        }

        /// <summary>
        /// 组键非法——包内重复；含空白。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Bad_Group_Key()
        {
            K3D_Pack? pack;
            string error;
            string duplicate = Head() + "#Pack\nName:pack.test\n#Groups\nCount:2\n1:hero|body|false|false|1|true|0|0|2|1\n2:hero|weapon|false|false|1|true|0|0|2|1\n#Binary\n";
            K3D_Pack_Read_Result duplicate_result = K3D_Pack_Reader.Read(Join(duplicate, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Group_Key, duplicate_result);
            Assert.Contains("组键包内重复", error);
            string blank = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n1:hero body|body|false|false|1|true|0|0|2|1\n#Binary\n";
            K3D_Pack_Read_Result blank_result = K3D_Pack_Reader.Read(Join(blank, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Group_Key, blank_result);
            Assert.Contains("组键非法", error);
        }

        /// <summary>
        /// 数据体长度不符——少一字节即拒。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Body_Length_Mismatch()
        {
            K3D_Pack? pack;
            string error;
            K3D_Pack_Read_Result result = K3D_Pack_Reader.Read(Join(Valid_Header(), new byte[63]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Length, result);
            Assert.Null(pack);
            Assert.Contains("数据体长度不符", error);
        }

        /// <summary>
        /// 数值越界——球数超出 u16 球号上限（长度先自证通过再触界）。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Ball_Count_Over_Max()
        {
            string header = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n1:big|body|false|false|1|true|0|0|70000|0\n#Binary\n";
            byte[] body = new byte[70000 * 4 + 70000 * 3 * 4];
            K3D_Pack? pack;
            string error;
            K3D_Pack_Read_Result result = K3D_Pack_Reader.Read(Join(header, body), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Value, result);
            Assert.Null(pack);
            Assert.Contains("球数越界", error);
        }

        /// <summary>
        /// 语义校验拒绝——活跃区间越界（构造抛异常）；帧数 0（计数护栏）。
        /// </summary>
        [Fact]
        public void Read_Should_Reject_Semantic_Invalid()
        {
            K3D_Pack? pack;
            string error;
            string bad_active = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n1:hero.body|body|false|false|1|true|0|1|1|0\n#Binary\n";
            K3D_Pack_Read_Result active_result = K3D_Pack_Reader.Read(Join(bad_active, new byte[16]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Semantic, active_result);
            Assert.Null(pack);
            Assert.Contains("构造校验拒绝", error);
            string zero_frame = Head() + "#Pack\nName:pack.test\n#Groups\nCount:1\n1:hero.body|body|false|false|0|true|0|0|1|0\n#Binary\n";
            K3D_Pack_Read_Result frame_result = K3D_Pack_Reader.Read(Join(zero_frame, new byte[0]), out pack, out error);
            Assert.Equal(K3D_Pack_Read_Result.Read_Fail_Semantic, frame_result);
            Assert.Contains("帧数 / 球数 / 胶囊数非法", error);
        }
    }
}
