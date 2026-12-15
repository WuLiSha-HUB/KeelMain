using System;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 编辑模型冒烟——拷贝面、实例增删改、类型与资产水位、引用拒绝、参数连续性、撤销。
    /// 数据面用 `KRT_Entity_Set` / `KRT_Deco_Set` 的真实解析器构造，不手搓查询面替身。
    /// </summary>
    public sealed class ED_Edit_Model_Tests
    {
        /// <summary>
        /// 版本头。
        /// </summary>
        /// <returns>头文本。</returns>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\n";
        }

        /// <summary>
        /// 一份合法实体数据集——三类型（一 breakable 两 deco）、一资产、各自参数齐备。
        /// 类型 2 / 3 供实例引用，类型 1 供「非 deco 拒绝」用例。
        /// </summary>
        /// <returns>文本。</returns>
        private static string Legal_Entity_Set()
        {
            return Head()
                + "Kind:Entity_Set\n"
                + "#EntitySet\nName:test\nNext_Type_Id:4\n"
                + "#Assets\n1:tree_mesh|res://a.tscn\n"
                + "#Types\n1:tree|breakable|1\n2:rock|deco|0\n3:bush|deco|0\n"
                + "#Params\n"
                + "1:1|radius|l|150000\n1:2|height|l|600000\n1:3|hp_max|l|100000\n1:4|block|b|true\n"
                + "1:5|pick_shape|b|true\n1:6|pick_radius|i|150000\n1:7|pick_height|i|600000\n"
                + "2:1|radius|l|100000\n2:2|height|l|120000\n"
                + "2:3|pick_shape|b|true\n2:4|pick_radius|i|100000\n2:5|pick_height|i|120000\n"
                + "3:1|radius|l|80000\n3:2|height|l|90000\n"
                + "3:3|pick_shape|b|true\n3:4|pick_radius|i|80000\n3:5|pick_height|i|90000\n";
        }

        /// <summary>
        /// 解析一份合法实体数据集。
        /// </summary>
        /// <returns>数据集查询面。</returns>
        private static I_Entity_Set Load_Set()
        {
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Encoding.UTF8.GetBytes(Legal_Entity_Set()), "entity.txt", null, out error);
            Assert.True(set != null, error);
            return set!;
        }

        /// <summary>
        /// 写 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_U16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>
        /// 写 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_I32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// 一份合法装饰物文件——两条实例，类型号指向 deco 类型（2 / 3）。
        /// </summary>
        /// <returns>文件字节。</returns>
        private static byte[] Legal_Deco_Bytes()
        {
            string head = Head() + "Kind:Deco_Set\n#Deco\nName:test\n#Binary\n";
            byte[] head_bytes = Encoding.UTF8.GetBytes(head);
            byte[] body = new byte[36];
            Write_U16(body, 0, 2);
            Write_I32(body, 2, 1000);
            Write_I32(body, 6, 2000);
            Write_I32(body, 10, 3000);
            Write_U16(body, 14, 0);
            Write_U16(body, 16, 1000);
            Write_U16(body, 18, 3);
            Write_I32(body, 20, 4000);
            Write_I32(body, 24, 5000);
            Write_I32(body, 28, 6000);
            Write_U16(body, 32, 500);
            Write_U16(body, 34, 1200);
            byte[] data = new byte[head_bytes.Length + body.Length];
            Array.Copy(head_bytes, 0, data, 0, head_bytes.Length);
            Array.Copy(body, 0, data, head_bytes.Length, body.Length);
            return data;
        }

        /// <summary>
        /// 解析一份合法装饰物文件。
        /// </summary>
        /// <returns>装饰物查询面。</returns>
        private static I_Deco_Set Load_Deco()
        {
            string error;
            KRT_Deco_Set? deco = KRT_Deco_Set.Load(Legal_Deco_Bytes(), "deco.bin", null, out error);
            Assert.True(deco != null, error);
            return deco!;
        }

        /// <summary>
        /// 从两份真实数据面拷入模型。
        /// </summary>
        /// <returns>编辑模型。</returns>
        private static ED_Edit_Model Load_Model()
        {
            return ED_Edit_Model.From(Load_Set(), Load_Deco());
        }

        /// <summary>
        /// 拷贝面——三表条数与两水位与来源一致。
        /// </summary>
        [Fact]
        public void From_Should_Copy_Three_Tables_And_Watermarks()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(3, model.Type_Count);
            Assert.Equal(1, model.Asset_Count);
            Assert.Equal(2, model.Instance_Count);
            Assert.Equal(4, model.Next_Type_Id);
            Assert.Equal(2, model.Next_Asset_Id);
            Assert.False(model.Dirty);
            ED_Edit_Model.Instance_Row? first = model.Get_Instance(0);
            Assert.True(first != null);
            Assert.Equal(2, first!.Type_Id);
            Assert.Equal(1000, first.X);
            Assert.Equal(3000, first.Z);
        }

        /// <summary>
        /// 放置——追加到末尾并置脏；非 deco 类型被拒。
        /// </summary>
        [Fact]
        public void Place_Instance_Should_Append_And_Reject_Non_Deco()
        {
            ED_Edit_Model model = Load_Model();
            ED_Edit_Result ok = model.Place_Instance(3, 7000, 8000, 9000);
            Assert.Equal(ED_Edit_Result.Edit_OK, ok);
            Assert.Equal(3, model.Instance_Count);
            Assert.True(model.Dirty);
            ED_Edit_Model.Instance_Row? placed = model.Get_Instance(2);
            Assert.True(placed != null);
            Assert.Equal(3, placed!.Type_Id);
            Assert.Equal(0, placed.Yaw);
            Assert.Equal(1000, placed.Scale);

            ED_Edit_Result rejected = model.Place_Instance(1, 0, 0, 0);
            Assert.Equal(ED_Edit_Result.Edit_Rejected, rejected);
            Assert.Equal(3, model.Instance_Count);
            Assert.True(model.Last_Error.Length > 0);
        }

        /// <summary>
        /// 移动与删除——越界一律拒绝，命中即改。
        /// </summary>
        [Fact]
        public void Move_And_Remove_Should_Guard_Index()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Move_Instance(5, 1, 2, 3));
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Move_Instance(0, 111, 222, 333));
            ED_Edit_Model.Instance_Row? moved = model.Get_Instance(0);
            Assert.True(moved != null);
            Assert.Equal(111, moved!.X);
            Assert.Equal(333, moved.Z);

            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Remove_Instance(9));
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Instance(1));
            Assert.Equal(1, model.Instance_Count);
        }

        /// <summary>
        /// 类型号水位——新增取水位并后移，删除不复用。
        /// </summary>
        [Fact]
        public void Add_Type_Should_Take_Watermark_And_Never_Reuse()
        {
            ED_Edit_Model model = Load_Model();
            int type_id;
            ED_Edit_Result added = model.Add_Type("grass", Entity_Category.Deco, 0, out type_id);
            Assert.Equal(ED_Edit_Result.Edit_OK, added);
            Assert.Equal(4, type_id);
            Assert.Equal(5, model.Next_Type_Id);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Type(4));

            int next_id;
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Type("stone", Entity_Category.Deco, 0, out next_id));
            Assert.Equal(5, next_id);
            Assert.Equal(6, model.Next_Type_Id);
            Assert.True(model.Get_Type(4) == null);
        }

        /// <summary>
        /// 类型删除——被实例引用时拒绝；键非法与重复也被拒。
        /// </summary>
        [Fact]
        public void Remove_Type_Should_Reject_When_Referenced()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Remove_Type(2));
            Assert.True(model.Get_Type(2) != null);

            int type_id;
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Add_Type("bad.key", Entity_Category.Deco, 0, out type_id));
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Add_Type("rock", Entity_Category.Deco, 0, out type_id));
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Add_Type("has space", Entity_Category.Deco, 0, out type_id));
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Add_Type("no_asset", Entity_Category.Deco, 99, out type_id));
        }

        /// <summary>
        /// 类型改名——自身同名放行，与他人重复被拒。
        /// </summary>
        [Fact]
        public void Update_Type_Should_Allow_Self_Rename()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Update_Type(2, "rock", 1));
            ED_Edit_Model.Type_Row? row = model.Get_Type(2);
            Assert.True(row != null);
            Assert.Equal(1, row!.Asset_Id);
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Update_Type(2, "bush", 0));
        }

        /// <summary>
        /// 参数——新增 / 覆盖 / 类型字符冲突 / 删除后序号连续。
        /// </summary>
        [Fact]
        public void Params_Should_Keep_Continuity_After_Removal()
        {
            ED_Edit_Model model = Load_Model();
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(2, "tint_hint", 7));
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(2, "tint_hint", 9));
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Set_Param_Int(2, "tint_hint", 1));
            ED_Edit_Model.Type_Row? row = model.Get_Type(2);
            Assert.True(row != null);
            Assert.Equal(6, row!.Params.Count);
            Assert.Equal("tint_hint", row.Params[5].Key);
            Assert.Equal("9", row.Params[5].Value_Text);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Param(2, "radius"));
            Assert.Equal(5, row!.Params.Count);
            Assert.Equal("height", row.Params[0].Key);
            Assert.Equal("tint_hint", row.Params[4].Key);
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Remove_Param(2, "radius"));
        }

        /// <summary>
        /// 资产——新增取水位、被引用时拒绝删除。
        /// </summary>
        [Fact]
        public void Asset_Should_Take_Watermark_And_Reject_Referenced_Removal()
        {
            ED_Edit_Model model = Load_Model();
            int asset_id;
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Asset("rock_mesh", "res://b.tscn", out asset_id));
            Assert.Equal(2, asset_id);
            Assert.Equal(3, model.Next_Asset_Id);
            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Add_Asset("rock_mesh", "", out asset_id));

            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Remove_Asset(1));
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Remove_Asset(2));
            Assert.Equal(1, model.Asset_Count);
        }

        /// <summary>
        /// 撤销——一步回退；栈空后撤销被拒并出声。
        /// </summary>
        [Fact]
        public void Undo_Should_Restore_And_Report_Empty_Stack()
        {
            ED_Edit_Model model = Load_Model();
            Assert.False(model.Can_Undo);
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Place_Instance(2, 1, 2, 3));
            Assert.True(model.Can_Undo);
            Assert.Equal(3, model.Instance_Count);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Undo());
            Assert.Equal(2, model.Instance_Count);
            Assert.False(model.Can_Undo);

            Assert.Equal(ED_Edit_Result.Edit_Rejected, model.Undo());
            Assert.True(model.Last_Error.Length > 0);
        }

        /// <summary>
        /// 撤销多步——三表与水位一起回退到各自动作前。
        /// </summary>
        [Fact]
        public void Undo_Should_Rollback_Multiple_Steps()
        {
            ED_Edit_Model model = Load_Model();
            int type_id;
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Add_Type("grass", Entity_Category.Deco, 0, out type_id));
            Assert.Equal(ED_Edit_Result.Edit_OK, model.Set_Param_Long(type_id, "radius", 5));
            Assert.Equal(5, model.Next_Type_Id);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Undo());
            ED_Edit_Model.Type_Row? row = model.Get_Type(4);
            Assert.True(row != null);
            Assert.Empty(row!.Params);

            Assert.Equal(ED_Edit_Result.Edit_OK, model.Undo());
            Assert.True(model.Get_Type(4) == null);
            // 水位一并回退：撤销的是「新增类型」这一步，动作前水位是 4。
            Assert.Equal(4, model.Next_Type_Id);
        }

        /// <summary>
        /// 深拷贝——改副本不影响原件。
        /// </summary>
        [Fact]
        public void Clone_Should_Be_Independent()
        {
            ED_Edit_Model model = Load_Model();
            ED_Edit_Model copy = model.Clone();
            Assert.Equal(ED_Edit_Result.Edit_OK, copy.Place_Instance(2, 1, 1, 1));
            Assert.Equal(3, copy.Instance_Count);
            Assert.Equal(2, model.Instance_Count);

            ED_Edit_Model.Type_Row? source_row = model.Get_Type(2);
            ED_Edit_Model.Type_Row? copy_row = copy.Get_Type(2);
            Assert.True(source_row != null);
            Assert.True(copy_row != null);
            copy_row!.Params.Add(new ED_Edit_Model.Param_Row());
            Assert.Equal(5, source_row!.Params.Count);
            Assert.Equal(6, copy_row.Params.Count);
        }
    }
}
