using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// Core Info 快照解析测试——版本头 / Core 段键值 / Units 段单元面。
    /// </summary>
    public class KC_Core_Snapshot_Tests
    {
        /// <summary>
        /// 完整串——版本头与两段全部解析出来。
        /// </summary>
        [Fact]
        public void Parse_Should_Split_Version_Core_And_Units()
        {
            string text =
                "#Keel\n" +
                "Protocol:0.15\n" +
                "Kind:Core_Info\n" +
                "#Core\n" +
                "Run_State:Running\n" +
                "Frame_Index:10\n" +
                "#Units\n" +
                "State:state.main_menu|1|1\n" +
                "Modal_Count:1\n" +
                "Modal_Top:modal.info|5|1\n" +
                "Cats_Count:2\n" +
                "Cats:cats.a|2|1\n" +
                "Cats:cats.b|3|2\n" +
                "Dogs_Count:0\n";
            KC_Core_Snapshot? snapshot = KC_Core_Snapshot.Parse(text);
            Assert.NotNull(snapshot);
            Assert.Equal("0.15", snapshot!.Protocol);
            Assert.Equal("Core_Info", snapshot.Kind);
            Assert.Equal(2, snapshot.Core_Items.Count);
            Assert.Equal("Run_State", snapshot.Core_Items[0].Key);
            Assert.Equal("Running", snapshot.Core_Items[0].Value);

            Assert.True(snapshot.Has_State);
            Assert.Equal("state.main_menu", snapshot.State.Name);
            Assert.Equal(1, snapshot.State.Unit_Id);
            Assert.Equal(1, snapshot.State.Type_Id);

            Assert.Equal(1, snapshot.Modal_Count);
            Assert.True(snapshot.Has_Modal_Top);
            Assert.Equal("modal.info", snapshot.Modal_Top.Name);

            Assert.Equal(2, snapshot.Cats_Count);
            Assert.Equal(2, snapshot.Cats.Count);
            Assert.Equal("cats.b", snapshot.Cats[1].Name);
            Assert.Equal(3, snapshot.Cats[1].Unit_Id);
            Assert.Equal(2, snapshot.Cats[1].Type_Id);

            Assert.Equal(0, snapshot.Dogs_Count);
            Assert.Empty(snapshot.Dogs);
        }

        /// <summary>
        /// 空值段——无当前态 / 空栈时对应标志为假。
        /// </summary>
        [Fact]
        public void Parse_Should_Report_Empty_State_And_Top()
        {
            string text =
                "#Keel\n" +
                "Protocol:0.15\n" +
                "Kind:Core_Info\n" +
                "#Units\n" +
                "State:\n" +
                "Modal_Count:0\n" +
                "Modal_Top:\n" +
                "Cats_Count:0\n" +
                "Dogs_Count:0\n";
            KC_Core_Snapshot? snapshot = KC_Core_Snapshot.Parse(text);
            Assert.NotNull(snapshot);
            Assert.False(snapshot!.Has_State);
            Assert.False(snapshot.Has_Modal_Top);
            Assert.Equal(0, snapshot.Modal_Count);
            Assert.Empty(snapshot.Cats);
            Assert.Empty(snapshot.Dogs);
        }

        /// <summary>
        /// 空输入——返回 null。
        /// </summary>
        [Fact]
        public void Parse_Empty_Should_Return_Null()
        {
            Assert.Null(KC_Core_Snapshot.Parse(string.Empty));
        }

        /// <summary>
        /// Commands 段——逐条解析指令码 / 实例号 / 单元名；系统段与指令号由指令码派生（系统层 -1 编为 0xFFFF 高半段）。
        /// </summary>
        [Fact]
        public void Parse_Should_Split_Commands()
        {
            string text =
                "#Keel\n" +
                "Protocol:0.20\n" +
                "Kind:Core_Info\n" +
                "#Commands\n" +
                "Cmd_Count:2\n" +
                "Cmd:0xFFFF0001|1|K_Cats_Core_Service\n" +
                "Cmd:0x00020005|7|TG_Cats_Cmd\n";
            KC_Core_Snapshot? snapshot = KC_Core_Snapshot.Parse(text);
            Assert.NotNull(snapshot);
            Assert.Equal(2, snapshot!.Commands.Count);
            Assert.Equal(-1, snapshot.Commands[0].System_Id);
            Assert.Equal(1, snapshot.Commands[0].Command_Id);
            Assert.Equal(1, snapshot.Commands[0].Unit_Id);
            Assert.Equal("K_Cats_Core_Service", snapshot.Commands[0].Name);
            Assert.Equal("0xFFFF0001", snapshot.Commands[0].Op_Text);
            Assert.Equal(2, snapshot.Commands[1].System_Id);
            Assert.Equal(5, snapshot.Commands[1].Command_Id);
            Assert.Equal(7, snapshot.Commands[1].Unit_Id);
            Assert.Equal("TG_Cats_Cmd", snapshot.Commands[1].Name);
        }
    }
}
