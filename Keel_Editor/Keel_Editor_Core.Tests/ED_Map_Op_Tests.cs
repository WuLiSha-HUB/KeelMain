using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>行为接口与注册表——键、按键取实现、未知键空态、入参默认值（K131）。</summary>
    public sealed class ED_Map_Op_Tests
    {
        /// <summary>
        /// 行为类型键——flatten；枚举外值（1 / -1）返回空串。
        /// </summary>
        [Fact]
        public void Type_Key_Should_Cover_Flatten()
        {
            Assert.Equal("flatten", ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Flatten));
            Assert.Equal(string.Empty, ED_Map_Op_Registry.Get_Type_Key((ED_Map_Op_Type)1));
            Assert.Equal(string.Empty, ED_Map_Op_Registry.Get_Type_Key((ED_Map_Op_Type)(-1)));
        }

        /// <summary>
        /// 按键取实现——flatten 键取回同型实现。
        /// </summary>
        [Fact]
        public void Registry_Should_Return_Op_For_Flatten_Key()
        {
            string key = ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Flatten);
            ED_Map_Op? op = ED_Map_Op_Registry.Get(key);
            Assert.NotNull(op);
            Assert.Equal(ED_Map_Op_Type.Flatten, op!.Get_Type());
            Assert.Equal(key, op.Get_Key());
        }

        /// <summary>
        /// 未知键——非键串与空串都返回 null（查空出声由调用方做）。
        /// </summary>
        [Fact]
        public void Registry_Should_Return_Null_For_Unknown_Key()
        {
            Assert.Null(ED_Map_Op_Registry.Get("foobar"));
            Assert.Null(ED_Map_Op_Registry.Get(string.Empty));
        }

        /// <summary>
        /// 行为入参默认值——零值（值类型默认）。
        /// </summary>
        [Fact]
        public void Args_Should_Default_To_Zero()
        {
            ED_Map_Op_Args args = new ED_Map_Op_Args();
            Assert.Equal(ED_Map_Layer.Pass, args.Layer);
            Assert.Equal(ED_Map_Brush_Type.Point, args.Brush_Type);
            Assert.Equal(0, args.Center_X);
            Assert.Equal(0, args.Center_Y);
            Assert.Equal(0, args.Value);
        }
    }
}
