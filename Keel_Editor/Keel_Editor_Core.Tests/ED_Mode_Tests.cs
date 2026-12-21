using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>模式注册表——默认「实体编辑」「RTS」「地形刷」三条；查键命中与未命中两态；对外数组是副本。</summary>
    public sealed class ED_Mode_Tests
    {
        /// <summary>默认注册表——「实体编辑」「RTS」「地形刷」三条，三字段齐备。</summary>
        [Fact]
        public void Create_Default_Should_Register_Entity_Change()
        {
            ED_Mode_Registry registry = ED_Mode_Registry.Create_Default();
            ED_Mode[] modes = registry.Get_All();
            Assert.Equal(3, modes.Length);
            Assert.Equal("entity_change", modes[0].Key);
            Assert.Equal("实体编辑", modes[0].Name);
            Assert.Equal("entity_change", modes[0].Input_Key);
            Assert.Equal("rts", modes[1].Key);
            Assert.Equal("RTS", modes[1].Name);
            Assert.Equal("rts", modes[1].Input_Key);
            Assert.Equal("brush", modes[2].Key);
            Assert.Equal("地形刷", modes[2].Name);
            Assert.Equal("brush", modes[2].Input_Key);
        }

        /// <summary>
        /// 查键——命中返回同一条目，未命中返回 null。
        /// </summary>
        [Fact]
        public void Find_Should_Return_Null_When_Missing()
        {
            ED_Mode_Registry registry = ED_Mode_Registry.Create_Default();
            ED_Mode? hit = registry.Find("entity_change");
            Assert.NotNull(hit);
            Assert.Equal("实体编辑", hit!.Name);
            Assert.Null(registry.Find("place"));
        }

        /// <summary>
        /// 对外数组是副本——调用方改数组不影响注册表。
        /// </summary>
        [Fact]
        public void Get_All_Should_Return_Copy()
        {
            ED_Mode_Registry registry = ED_Mode_Registry.Create_Default();
            ED_Mode[] modes = registry.Get_All();
            modes[0] = new ED_Mode();
            Assert.Equal(3, registry.Get_All().Length);
            Assert.Equal("实体编辑", registry.Get_All()[0].Name);
        }
    }
}
