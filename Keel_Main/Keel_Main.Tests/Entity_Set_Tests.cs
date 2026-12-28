using System;
using System.IO;
using System.Text;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 实体数据集冒烟——三段解析、查询面、十三条校验的关键拒绝项、仓库真实文件对账。
    /// </summary>
    public sealed class Entity_Set_Tests
    {
        /// <summary>
        /// 版本头。
        /// </summary>
        /// <returns>头文本。</returns>
        private static string Head()
        {
            return "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Entity_Set\n";
        }

        /// <summary>
        /// 文本转文件字节。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <returns>字节。</returns>
        private static byte[] Utf8(string text)
        {
            return Encoding.UTF8.GetBytes(text);
        }

        /// <summary>
        /// 一份合法数据集——两类两参数，覆盖 deco 与 breakable。
        /// </summary>
        /// <returns>文本。</returns>
        private static string Legal()
        {
            return Head()
                + "#EntitySet\nName:test\nNext_Type_Id:3\n"
                + "#Assets\n1:tree_mesh|res://a.tscn\n"
                + "#Types\n1:tree|breakable|1\n2:rock|deco|0\n"
                + "#Params\n"
                + "1:1|radius|l|150000\n1:2|height|l|600000\n1:3|hp_max|l|100000\n1:4|block|b|true\n"
                + "1:5|pick_shape|b|true\n1:6|pick_radius|i|150000\n1:7|pick_height|i|600000\n1:8|pass_level|s|walk\n"
                + "2:1|radius|l|100000\n2:2|height|l|120000\n"
                + "2:3|pick_shape|b|false\n2:4|pick_radius|i|100000\n2:5|pick_height|i|120000\n2:6|pass_level|s|walk\n";
        }

        /// <summary>
        /// 合法数据集——类型数、资产数、水位与各查询面取值正确。
        /// </summary>
        [Fact]
        public void Load_Should_Index_Types_Assets_And_Params()
        {
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(Legal()), "entity.txt", null, out error);
            Assert.True(set != null, error);
            Assert.Equal(2, set!.Type_Count);
            Assert.Equal(1, set.Asset_Count);
            Assert.Equal(3, set.Next_Type_Id);
            Assert.Equal(1, set.Find_Type("tree"));
            Assert.Equal(2, set.Find_Type("rock"));
            Assert.Equal(0, set.Find_Type("missing"));
            Assert.Equal("tree", set.Get_Type_Key(1));
            Assert.Equal(Entity_Category.Breakable, set.Get_Category(1));
            Assert.Equal(Entity_Category.Deco, set.Get_Category(2));
            Assert.Equal(1, set.Get_Asset_Id(1));
            Assert.Equal("tree_mesh", set.Get_Asset_Key(1));
            Assert.Equal("res://a.tscn", set.Get_Asset_Path(1));
            Assert.Equal(150000L, set.Get_Long(1, "radius"));
            Assert.Equal(600000L, set.Get_Long(1, "height"));
            Assert.True(set.Get_Bool(1, "block"));
            Assert.True(set.Get_Bool(1, "pick_shape"));
            Assert.Equal(150000, set.Get_Int(1, "pick_radius"));
            Assert.Equal(600000, set.Get_Int(1, "pick_height"));
            Assert.False(set.Get_Bool(2, "pick_shape"));
            Assert.Equal(8, set.Get_Param_Count(1));
            Assert.Equal("radius", set.Get_Param_Key(1, 0));
            Assert.True(set.Has_Param(2, "height"));
            Assert.False(set.Has_Param(2, "hp_max"));
            Assert.Equal(string.Empty, set.Last_Error);
            Assert.NotEqual("0", set.Hash);
        }

        /// <summary>
        /// 参数类型字符不符——返回默认值并出声（不静默）。
        /// </summary>
        [Fact]
        public void Get_Should_Report_Kind_Mismatch()
        {
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(Legal()), "entity.txt", null, out error);
            Assert.True(set != null, error);
            Assert.Equal(0L, set!.Get_Long(1, "block"));
            Assert.Contains("类型字符不符", set.Last_Error);
        }
        /// <summary>
        /// 参数类型字符——四种类型字符各一条，越界给空串。
        /// </summary>
        [Fact]
        public void Get_Param_Kind_Should_Report_Four_Kinds()
        {
            string text = Head()
                + "#EntitySet\nName:k\nNext_Type_Id:2\n"
                + "#Assets\n"
                + "#Types\n1:test_buff|buff|0\n"
                + "#Params\n"
                + "1:1|mod_target|s|hp_max\n1:2|mod_op|s|add\n1:3|default_value|l|0\n"
                + "1:4|duration_ms|i|0\n1:5|stack_max|i|1\n1:6|dispellable|b|true\n";
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(text), "entity.txt", null, out error);
            Assert.True(set != null, error);
            Assert.Equal("s", set!.Get_Param_Kind(1, 0));
            Assert.Equal("l", set.Get_Param_Kind(1, 2));
            Assert.Equal("i", set.Get_Param_Kind(1, 3));
            Assert.Equal("b", set.Get_Param_Kind(1, 5));
            Assert.Equal(string.Empty, set.Get_Param_Kind(1, 6));
            Assert.Equal(string.Empty, set.Get_Param_Kind(2, 0));
        }
        /// <summary>
        /// 资产按序号取号——资产号不保证连续，越界给 0。
        /// </summary>
        [Fact]
        public void Get_Asset_Id_At_Should_Walk_Asset_Table()
        {
            string text = Head()
                + "#EntitySet\nName:a\nNext_Type_Id:2\n"
                + "#Assets\n3:first|res://a.tscn\n7:second|\n"
                + "#Types\n1:tree|breakable|3\n"
                + "#Params\n1:1|radius|l|1000\n1:2|height|l|2000\n1:3|hp_max|l|3000\n1:4|block|b|false\n"
                + "1:5|pick_shape|b|true\n1:6|pick_radius|i|1000\n1:7|pick_height|i|2000\n1:8|pass_level|s|walk\n";
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(text), "entity.txt", null, out error);
            Assert.True(set != null, error);
            Assert.Equal(2, set!.Asset_Count);
            Assert.Equal(3, set.Get_Asset_Id_At(0));
            Assert.Equal(7, set.Get_Asset_Id_At(1));
            Assert.Equal(0, set.Get_Asset_Id_At(2));
            Assert.Equal(0, set.Get_Asset_Id_At(-1));
        }

        /// <summary>
        /// 类型号重复——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Duplicate_Type_Id()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:3\n"
                + "#Types\n1:rock|deco|0\n1:tree|deco|0\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("类型号重复", error);
        }

        /// <summary>
        /// 类型号超出水位——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Type_Id_Above_Watermark()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:1\n"
                + "#Types\n1:rock|deco|0\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("类型号超出水位", error);
        }

        /// <summary>
        /// 水位缺失——按最大号 + 1 推定并出声，装载仍成功。
        /// </summary>
        [Fact]
        public void Load_Should_Derive_Watermark_When_Missing()
        {
            string text = Head()
                + "#EntitySet\nName:t\n"
                + "#Types\n2:rock|deco|0\n"
                + "#Params\n2:1|radius|l|1\n2:2|height|l|1\n"
                + "2:3|pick_shape|b|true\n2:4|pick_radius|i|1\n2:5|pick_height|i|1\n2:6|pass_level|s|walk\n";
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error);
            Assert.True(set != null, error);
            Assert.Equal(3, set!.Next_Type_Id);
            Assert.Contains("Next_Type_Id", set.Last_Error);
        }

        /// <summary>
        /// 类别非法——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Unknown_Category()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|unit|0\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("类别非法", error);
        }

        /// <summary>
        /// 参数键不属本类别——整包拒绝（防拼错键静默无效）。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Param_Not_Allowed()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|deco|0\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n1:3|hp_max|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("参数键不属本类别", error);
        }

        /// <summary>
        /// 缺必填参数——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Missing_Required_Param()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|deco|0\n"
                + "#Params\n1:1|radius|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("缺必填参数", error);
        }

        /// <summary>
        /// 参数号不连续——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Param_Index_Gap()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|deco|0\n"
                + "#Params\n1:1|radius|l|1\n1:3|height|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("参数号必须从 1 连续", error);
        }

        /// <summary>
        /// 资产号未登记——整包拒绝。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Unregistered_Asset()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|deco|9\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("资产号未登记", error);
        }

        /// <summary>
        /// 引用类别不符——`grant_buff` 指向 skill 类型即拒。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Reference_Category_Mismatch()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:3\n"
                + "#Types\n1:sword|item|0\n2:slash|skill|0\n"
                + "#Params\n"
                + "1:1|radius|l|1\n1:2|height|l|1\n1:3|grant_buff|i|2\n"
                + "1:4|pick_shape|b|true\n1:5|pick_radius|i|1\n1:6|pick_height|i|1\n1:7|pass_level|s|walk\n"
                + "2:1|cd_ms|i|1000\n2:2|cast_ms|i|100\n2:3|range|l|100\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("引用类别不符", error);
        }

        /// <summary>
        /// 缺点击盒参数——四类之一缺任一键即整包拒。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Missing_Pick_Param()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:rock|deco|0\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n"
                + "1:3|pick_shape|b|true\n1:4|pick_radius|i|1\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error));
            Assert.Contains("缺必填参数", error);
            Assert.Contains("pick_height", error);
        }

        /// <summary>
        /// 排除类带点击盒参数——`projectile` / `buff` 出现即整包拒。
        /// </summary>
        [Fact]
        public void Load_Should_Reject_Pick_Param_On_Excluded_Category()
        {
            string projectile = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:bolt|projectile|0\n"
                + "#Params\n1:1|radius|l|1\n1:2|height|l|1\n1:3|speed|l|1\n1:4|life_ms|i|1\n"
                + "1:5|pick_shape|b|true\n";
            string error;
            Assert.Null(KRT_Entity_Set.Load(Utf8(projectile), "e.txt", null, out error));
            Assert.Contains("参数键不属本类别", error);

            string buff = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:2\n"
                + "#Types\n1:hp|buff|0\n"
                + "#Params\n1:1|mod_target|s|hp_max\n1:2|mod_op|s|add\n"
                + "1:3|duration_ms|i|0\n1:4|stack_max|i|1\n1:5|dispellable|b|true\n"
                + "1:6|pick_radius|i|1\n";
            Assert.Null(KRT_Entity_Set.Load(Utf8(buff), "e.txt", null, out error));
            Assert.Contains("参数键不属本类别", error);
        }

        /// <summary>
        /// 四类带齐点击盒三参数即通过——形状布尔两向可读，半径与高度按 int 取。
        /// </summary>
        [Fact]
        public void Load_Should_Accept_Four_Pick_Categories()
        {
            string text = Head()
                + "#EntitySet\nName:t\nNext_Type_Id:5\n"
                + "#Types\n1:ornament|deco|0\n2:tree|breakable|0\n3:hero|pawn|0\n4:blade|item|0\n"
                + "#Params\n"
                + "1:1|radius|l|1\n1:2|height|l|1\n1:3|pick_shape|b|false\n1:4|pick_radius|i|10\n1:5|pick_height|i|20\n1:6|pass_level|s|walk\n"
                + "2:1|radius|l|1\n2:2|height|l|1\n2:3|hp_max|l|1\n2:4|block|b|true\n"
                + "2:5|pick_shape|b|true\n2:6|pick_radius|i|30\n2:7|pick_height|i|40\n2:8|pass_level|s|walk\n"
                + "3:1|radius|l|1\n3:2|height|l|1\n3:3|hp_max|l|1\n3:4|move_speed|l|1\n3:5|slot_count|i|1\n"
                + "3:6|pick_shape|b|true\n3:7|pick_radius|i|50\n3:8|pick_height|i|60\n3:9|pass_level|s|walk\n"
                + "4:1|radius|l|1\n4:2|height|l|1\n4:3|pick_shape|b|true\n4:4|pick_radius|i|70\n4:5|pick_height|i|80\n4:6|pass_level|s|walk\n";
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(Utf8(text), "e.txt", null, out error);
            Assert.True(set != null, error);
            Assert.False(set!.Get_Bool(1, "pick_shape"));
            Assert.Equal(10, set.Get_Int(1, "pick_radius"));
            Assert.Equal(20, set.Get_Int(1, "pick_height"));
            Assert.True(set.Get_Bool(2, "pick_shape"));
            Assert.Equal(30, set.Get_Int(2, "pick_radius"));
            Assert.Equal(40, set.Get_Int(2, "pick_height"));
            Assert.Equal(50, set.Get_Int(3, "pick_radius"));
            Assert.Equal(60, set.Get_Int(3, "pick_height"));
            Assert.Equal(70, set.Get_Int(4, "pick_radius"));
            Assert.Equal(80, set.Get_Int(4, "pick_height"));
        }

        /// <summary>
        /// 仓库真实文件对账——九类型、水位 10、七类全覆盖、deco 参数可读。
        /// </summary>
        [Fact]
        public void Load_Should_Match_Real_Data_File()
        {
            string? path = Find_Data_File();
            Assert.True(path != null, "未找到仓库 Data/entity_base.txt——本用例是仓库资产契约");
            byte[] data = File.ReadAllBytes(path!);
            string error;
            KRT_Entity_Set? set = KRT_Entity_Set.Load(data, path!, null, out error);
            Assert.True(set != null, error);
            Assert.Equal(12, set!.Type_Count);
            Assert.Equal(13, set.Next_Type_Id);
            Assert.Equal(9, set.Asset_Count);
            int deco_type = set.Find_Type("pine_ornament");
            Assert.True(deco_type > 0);
            Assert.Equal(Entity_Category.Deco, set.Get_Category(deco_type));
            Assert.Equal(150000L, set.Get_Long(deco_type, "radius"));
            Assert.Equal(1, set.Get_Int(deco_type, "tint"));
            int migrated = set.Find_Type("deco_tree_pine");
            Assert.True(migrated > 0);
            Assert.Equal(Entity_Category.Deco, set.Get_Category(migrated));
            Assert.Equal(1, set.Get_Asset_Id(migrated));
            int footman = set.Find_Type("footman");
            Assert.Equal(Entity_Category.Pawn, set.Get_Category(footman));
            Assert.Equal(9, set.Get_Param_Count(footman));
            Assert.Equal(6, set.Get_Int(footman, "slot_count"));
            Assert.True(set.Get_Bool(footman, "pick_shape"));
            Assert.Equal(35000, set.Get_Int(footman, "pick_radius"));
            Assert.Equal(180000, set.Get_Int(footman, "pick_height"));
            int fireball = set.Find_Type("fireball");
            Assert.False(set.Has_Param(fireball, "pick_shape"));
            Assert.Equal(string.Empty, set.Last_Error);
        }

        /// <summary>
        /// 自可执行目录上溯找仓库 `Data/entity_base.txt`——最多 10 层。
        /// </summary>
        /// <returns>文件绝对路径；未找到为 null。</returns>
        private static string? Find_Data_File()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10; i = i + 1)
            {
                string candidate = Path.Combine(dir, "Data", "entity_base.txt");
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
