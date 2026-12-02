using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 画面帧快照解析测试——版本头跳过 / 段名保留原样 / 行序保持数据源顺序。
    /// </summary>
    public class KC_Frame_Snapshot_Tests
    {
        /// <summary>
        /// 完整串——跳版本头，按段展开为「段 / 键 / 值」行，重复段名不合并。
        /// </summary>
        [Fact]
        public void Parse_Should_Split_Sections_Into_Rows()
        {
            string text =
                "#Keel\n" +
                "Protocol:0.20\n" +
                "Kind:Frame_View\n" +
                "#Frame\n" +
                "Frame_Index:9\n" +
                "#state.world\n" +
                "阶段:World\n" +
                "实体数:6\n" +
                "#tg.dogs.entity\n" +
                "Entity:1|500|-200|0|300\n" +
                "#tg.dogs.entity\n" +
                "Entity:2|600|-200|0|300\n";
            KC_Frame_Snapshot? snapshot = KC_Frame_Snapshot.Parse(text);
            Assert.NotNull(snapshot);
            Assert.Equal(5, snapshot!.Rows.Count);

            Assert.Equal("Frame", snapshot.Rows[0].Section);
            Assert.Equal("Frame_Index", snapshot.Rows[0].Key);
            Assert.Equal("9", snapshot.Rows[0].Value);

            Assert.Equal("state.world", snapshot.Rows[1].Section);
            Assert.Equal("阶段", snapshot.Rows[1].Key);
            Assert.Equal("World", snapshot.Rows[1].Value);

            Assert.Equal("tg.dogs.entity", snapshot.Rows[3].Section);
            Assert.Equal("tg.dogs.entity", snapshot.Rows[4].Section);
            Assert.Equal("Entity:1|500|-200|0|300", snapshot.Rows[3].Key + ":" + snapshot.Rows[3].Value);
            Assert.Equal("Entity:2|600|-200|0|300", snapshot.Rows[4].Key + ":" + snapshot.Rows[4].Value);
        }

        /// <summary>
        /// 只有版本头——没有段，行序列为空。
        /// </summary>
        [Fact]
        public void Parse_Version_Only_Should_Produce_No_Rows()
        {
            string text =
                "#Keel\n" +
                "Protocol:0.20\n" +
                "Kind:Frame_View\n";
            KC_Frame_Snapshot? snapshot = KC_Frame_Snapshot.Parse(text);
            Assert.NotNull(snapshot);
            Assert.Empty(snapshot!.Rows);
        }

        /// <summary>
        /// 空输入——返回 null。
        /// </summary>
        [Fact]
        public void Parse_Empty_Should_Return_Null()
        {
            Assert.Null(KC_Frame_Snapshot.Parse(string.Empty));
        }
    }
}
