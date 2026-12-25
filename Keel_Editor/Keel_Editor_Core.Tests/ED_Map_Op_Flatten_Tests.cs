using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 平整化行为——取锚点（中心点）当前高度，笔刷内全部顶点写成该值（K132）。
    /// 小图 3×2（顶点 4×3）· 锚点 (1,1) = 1250 · 其余顶点 500。
    /// </summary>
    public sealed class ED_Map_Op_Flatten_Tests
    {
        /// <summary>
        /// 构造 3×2 小图模型——顶点 (1,1) 设 1250 作锚点，其余顶点设 500。
        /// </summary>
        /// <returns>地图编辑模型。</returns>
        private static ED_Map_Edit_Model Build_Model()
        {
            KSM_Map_Local map = new KSM_Map_Local(3, 2, 100000);
            map.Add_Terrain("grass", 0, 1000, true);
            for (int vy = 0; vy <= 2; vy = vy + 1)
            {
                for (int vx = 0; vx <= 3; vx = vx + 1)
                {
                    map.Set_Vertex_Height(vx, vy, 500);
                }
            }
            map.Set_Vertex_Height(1, 1, 1250);
            return ED_Map_Edit_Model.From(map);
        }

        /// <summary>
        /// 平整化写入——circle_1 中心 (1,1) → 笔刷内 5 点全 == 锚点 1250，笔刷外不动。
        /// </summary>
        [Fact]
        public void Flatten_Should_Write_Brush_Points_To_Anchor_Height()
        {
            ED_Map_Edit_Model model = Build_Model();
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = ED_Map_Brush_Type.Circle_1,
                Center_X = 1,
                Center_Y = 1
            };
            ED_Map_Edit_Result result = op!.Apply(model, args);
            Assert.Equal(ED_Map_Edit_Result.Edit_OK, result);

            Assert.Equal(1250, model.Get_Vertex_Height(1, 1));
            Assert.Equal(1250, model.Get_Vertex_Height(1, 0));
            Assert.Equal(1250, model.Get_Vertex_Height(0, 1));
            Assert.Equal(1250, model.Get_Vertex_Height(2, 1));
            Assert.Equal(1250, model.Get_Vertex_Height(1, 2));
            Assert.Equal(500, model.Get_Vertex_Height(0, 0));
            Assert.Equal(500, model.Get_Vertex_Height(2, 0));
            Assert.Equal(500, model.Get_Vertex_Height(3, 0));
            Assert.Equal(500, model.Get_Vertex_Height(3, 1));
            Assert.Equal(500, model.Get_Vertex_Height(0, 2));
            Assert.Equal(500, model.Get_Vertex_Height(2, 2));
            Assert.Equal(500, model.Get_Vertex_Height(3, 2));
        }

        /// <summary>
        /// 层校验——非 height 层（pass / terrain）拒绝，模型不动。
        /// </summary>
        [Fact]
        public void Flatten_Should_Reject_Non_Height_Layer()
        {
            ED_Map_Edit_Model model = Build_Model();
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args pass_args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Pass,
                Brush_Type = ED_Map_Brush_Type.Circle_1,
                Center_X = 1,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, op!.Apply(model, pass_args));
            ED_Map_Op_Args terrain_args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Terrain,
                Brush_Type = ED_Map_Brush_Type.Circle_1,
                Center_X = 1,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, op!.Apply(model, terrain_args));
            Assert.Equal(500, model.Get_Vertex_Height(1, 0));
            Assert.Equal(1250, model.Get_Vertex_Height(1, 1));
        }

        /// <summary>
        /// 中心图外——顶点网格 0..3 × 0..2，中心 (4,1) 拒绝。
        /// </summary>
        [Fact]
        public void Flatten_Should_Reject_Center_Outside_Grid()
        {
            ED_Map_Edit_Model model = Build_Model();
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = ED_Map_Brush_Type.Point,
                Center_X = 4,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, op!.Apply(model, args));
            Assert.Equal(500, model.Get_Vertex_Height(3, 1));
        }

        /// <summary>
        /// 笔刷类型非法——枚举外值 99 拒绝。
        /// </summary>
        [Fact]
        public void Flatten_Should_Reject_Invalid_Brush_Type()
        {
            ED_Map_Edit_Model model = Build_Model();
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = (ED_Map_Brush_Type)99,
                Center_X = 1,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, op!.Apply(model, args));
        }

        /// <summary>
        /// 模型为空——拒绝。
        /// </summary>
        [Fact]
        public void Flatten_Should_Reject_Null_Model()
        {
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = ED_Map_Brush_Type.Circle_1,
                Center_X = 1,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_Rejected, op!.Apply(null!, args));
        }

        /// <summary>
        /// 幂等——同参连跑两次结果一致（全 1250），第二次不产生新值。
        /// </summary>
        [Fact]
        public void Flatten_Should_Be_Idempotent()
        {
            ED_Map_Edit_Model model = Build_Model();
            ED_Map_Op? op = ED_Map_Op_Registry.Get("flatten");
            Assert.NotNull(op);
            ED_Map_Op_Args args = new ED_Map_Op_Args
            {
                Layer = ED_Map_Layer.Height,
                Brush_Type = ED_Map_Brush_Type.Circle_1,
                Center_X = 1,
                Center_Y = 1
            };
            Assert.Equal(ED_Map_Edit_Result.Edit_OK, op!.Apply(model, args));
            Assert.Equal(ED_Map_Edit_Result.Edit_OK, op.Apply(model, args));
            Assert.Equal(1250, model.Get_Vertex_Height(1, 0));
            Assert.Equal(1250, model.Get_Vertex_Height(1, 2));
            Assert.Equal(500, model.Get_Vertex_Height(0, 0));
        }
    }
}
