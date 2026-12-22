using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>行为接口与注册表——三型键、按键取实现（三型可插）、未知键空态、入参默认值（K131）。</summary>
    public sealed class ED_Map_Op_Tests
    {
        /// <summary>
        /// 行为类型键——三型各一小写键（flatten / cliff / line）；枚举外值（3 / -1）返回空串。
        /// </summary>
        [Fact]
        public void Type_Keys_Should_Cover_Three_Types()
        {
            Assert.Equal("flatten", ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Flatten));
            Assert.Equal("cliff", ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Cliff));
            Assert.Equal("line", ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Line));
            Assert.Equal(string.Empty, ED_Map_Op_Registry.Get_Type_Key((ED_Map_Op_Type)3));
            Assert.Equal(string.Empty, ED_Map_Op_Registry.Get_Type_Key((ED_Map_Op_Type)(-1)));
        }

        /// <summary>
        /// 三型可插——键往返取回同型实现（键与类型对位），三型实现互不相同。
        /// </summary>
        [Fact]
        public void Registry_Should_Return_Op_For_Each_Key()
        {
            ED_Map_Op_Type[] types = new ED_Map_Op_Type[] { ED_Map_Op_Type.Flatten, ED_Map_Op_Type.Cliff, ED_Map_Op_Type.Line };
            for (int i = 0; i < types.Length; i = i + 1)
            {
                string key = ED_Map_Op_Registry.Get_Type_Key(types[i]);
                ED_Map_Op? op = ED_Map_Op_Registry.Get(key);
                Assert.NotNull(op);
                Assert.Equal(types[i], op!.Get_Type());
                Assert.Equal(key, op.Get_Key());
            }
            ED_Map_Op? flatten = ED_Map_Op_Registry.Get("flatten");
            ED_Map_Op? cliff = ED_Map_Op_Registry.Get("cliff");
            ED_Map_Op? line = ED_Map_Op_Registry.Get("line");
            Assert.NotSame(flatten, cliff);
            Assert.NotSame(cliff, line);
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
        /// 行为入参默认值——零与空 Path（值类型默认）。
        /// </summary>
        [Fact]
        public void Args_Should_Default_To_Zero_And_Null_Path()
        {
            ED_Map_Op_Args args = new ED_Map_Op_Args();
            Assert.Equal(ED_Map_Layer.Pass, args.Layer);
            Assert.Equal(ED_Map_Brush_Type.Point, args.Brush_Type);
            Assert.Equal(0, args.Center_X);
            Assert.Equal(0, args.Center_Y);
            Assert.Equal(0, args.Value);
            Assert.Null(args.Path);
        }

        /// <summary>
        /// 行为入参可带路径——路径逐点坐标保真（划线用），其余字段原样读回。
        /// </summary>
        [Fact]
        public void Args_Should_Carry_Path_Points()
        {
            ED_Map_Point[] path = new ED_Map_Point[] { new ED_Map_Point { X = 3, Y = 4 }, new ED_Map_Point { X = 5, Y = 6 } };
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = ED_Map_Brush_Type.Circle_2,
                Center_X = 7,
                Center_Y = 8,
                Value = 1500,
                Path = path
            };
            Assert.NotNull(args.Path);
            Assert.Equal(2, args.Path!.Length);
            Assert.Equal(3, args.Path[0].X);
            Assert.Equal(4, args.Path[0].Y);
            Assert.Equal(5, args.Path[1].X);
            Assert.Equal(6, args.Path[1].Y);
            Assert.Equal(ED_Map_Layer.Height, args.Layer);
            Assert.Equal(ED_Map_Brush_Type.Circle_2, args.Brush_Type);
            Assert.Equal(7, args.Center_X);
            Assert.Equal(8, args.Center_Y);
            Assert.Equal(1500, args.Value);
        }
    }
}
