using System;
using System.IO;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 装饰物装载冒烟——实例解析、长度校验拒绝、载体种类拒绝、仓库真实文件对账。
    /// </summary>
    public sealed class Deco_Set_Tests
    {
        /// <summary>
        /// 版本头 + 头段 + 二进制段标记——协议取当前程序集主次两段。
        /// </summary>
        /// <returns>头文本。</returns>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Deco_Set\n#Deco\nName:test\n#Binary\n";
        }

        /// <summary>
        /// 拼合头文本与实例体。
        /// </summary>
        /// <param name="body">实例体字节。</param>
        /// <returns>文件字节。</returns>
        private static byte[] Pack(byte[] body)
        {
            byte[] head = System.Text.Encoding.UTF8.GetBytes(Head());
            byte[] data = new byte[head.Length + body.Length];
            Array.Copy(head, 0, data, 0, head.Length);
            Array.Copy(body, 0, data, head.Length, body.Length);
            return data;
        }

        /// <summary>
        /// 生成若干条实例体——类型号 3，坐标按序号递增，朝向 500，缩放 1000。
        /// </summary>
        /// <param name="count">条数。</param>
        /// <returns>实例体字节。</returns>
        private static byte[] Body(int count)
        {
            byte[] data = new byte[count * KRT_Deco_Set.Instance_Bytes];
            for (int i = 0; i < count; i = i + 1)
            {
                int at = i * KRT_Deco_Set.Instance_Bytes;
                Write_U16(data, at, 3);
                Write_I32(data, at + 2, 1000 * (i + 1));
                Write_I32(data, at + 6, 2000 * (i + 1));
                Write_I32(data, at + 10, 3000);
                Write_U16(data, at + 14, 500);
                Write_U16(data, at + 16, 1000);
            }
            return data;
        }

        /// <summary>
        /// 写 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="data">字节。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">值。</param>
        private static void Write_U16(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>
        /// 写 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="data">字节。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">值。</param>
        private static void Write_I32(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
            data[offset + 2] = (byte)((value >> 16) & 0xFF);
            data[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// 定位二进制段标记起点——与解析器同语义，供真实文件对账。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点；未找到为 -1。</returns>
        private static int Find_Tag(byte[] data)
        {
            byte[] tag = System.Text.Encoding.UTF8.GetBytes("#Binary\n");
            int limit = data.Length - tag.Length;
            for (int i = 0; i <= limit; i = i + 1)
            {
                bool hit = true;
                for (int k = 0; k < tag.Length; k = k + 1)
                {
                    if (data[i + k] != tag[k])
                    {
                        hit = false;
                        break;
                    }
                }
                if (hit == true)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 合法文件——实例数与字段值可逐条取回。
        /// </summary>
        [Fact]
        public void Load_Should_Parse_Instances()
        {
            byte[] data = Pack(Body(2));
            string error;
            KRT_Deco_Set? set = KRT_Deco_Set.Load(data, "deco_test.bin", null, out error);
            Assert.True(set != null, error);
            Assert.Equal(2, set!.Count);
            Deco_Instance? first = set.Get_Instance(0);
            Assert.True(first.HasValue);
            Assert.Equal(3, first!.Value.Type_Id);
            Assert.Equal(1000, first.Value.X);
            Assert.Equal(2000, first.Value.Y);
            Assert.Equal(3000, first.Value.Z);
            Assert.Equal(500, first.Value.Yaw);
            Assert.Equal(1000, first.Value.Scale);
            Deco_Instance? second = set.Get_Instance(1);
            Assert.True(second.HasValue);
            Assert.Equal(2000, second!.Value.X);
            Assert.False(set.Get_Instance(2).HasValue);
            Assert.Equal(string.Empty, set.Last_Error);
        }

        /// <summary>
        /// 实例体长度不是 18 的整数倍——整包拒绝并出声。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Incomplete_Instance()
        {
            byte[] body = Body(1);
            byte[] longer = new byte[body.Length + 1];
            Array.Copy(body, longer, body.Length);
            string error;
            KRT_Deco_Set? set = KRT_Deco_Set.Load(Pack(longer), "deco_bad.bin", null, out error);
            Assert.Null(set);
            Assert.Contains("实例体长度", error);
        }

        /// <summary>
        /// 缺少二进制段标记——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Missing_Binary_Tag()
        {
            byte[] data = System.Text.Encoding.UTF8.GetBytes("#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Deco_Set\n");
            string error;
            KRT_Deco_Set? set = KRT_Deco_Set.Load(data, "deco_no_tag.bin", null, out error);
            Assert.Null(set);
            Assert.Contains("缺少二进制段标记", error);
        }

        /// <summary>
        /// 载体种类不符——整包拒绝（防止把地图当装饰物装载）。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Kind_Mismatch()
        {
            byte[] head = System.Text.Encoding.UTF8.GetBytes("#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Map\n#Binary\n");
            byte[] body = Body(1);
            byte[] data = new byte[head.Length + body.Length];
            Array.Copy(head, 0, data, 0, head.Length);
            Array.Copy(body, 0, data, head.Length, body.Length);
            string error;
            KRT_Deco_Set? set = KRT_Deco_Set.Load(data, "deco_wrong_kind.bin", null, out error);
            Assert.Null(set);
            Assert.Contains("载体种类不符", error);
        }

        /// <summary>
        /// 仓库真实文件对账——装载条数必须等于 (文件长 − 实例体起点) ÷ 18。
        /// </summary>
        [Fact]
        public void Load_Should_Match_Real_Data_File()
        {
            string? path = Find_Data_File();
            Assert.True(path != null, "未找到仓库 Data/deco_base.bin——本用例是仓库资产契约");
            byte[] data = File.ReadAllBytes(path!);
            int tag = Find_Tag(data);
            Assert.True(tag >= 0, "真实文件缺少 #Binary 标记");
            int body_length = data.Length - (tag + "#Binary\n".Length);
            Assert.Equal(0, body_length % KRT_Deco_Set.Instance_Bytes);
            string error;
            KRT_Deco_Set? set = KRT_Deco_Set.Load(data, path!, null, out error);
            Assert.True(set != null, error);
            Assert.Equal(body_length / KRT_Deco_Set.Instance_Bytes, set!.Count);
            Assert.Equal(string.Empty, set.Last_Error);
        }

        /// <summary>
        /// 自可执行目录上溯找仓库 `Data/deco_base.bin`——最多 10 层。
        /// </summary>
        /// <returns>文件绝对路径；未找到为 null。</returns>
        private static string? Find_Data_File()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10; i = i + 1)
            {
                string candidate = Path.Combine(dir, "Data", "deco_base.bin");
                if (File.Exists(candidate) == true)
                {
                    return candidate;
                }
                DirectoryInfo? parent = Directory.GetParent(dir);
                if (parent == null)
                {
                    break;
                }
                dir = parent.FullName;
            }
            return null;
        }
    }
}
