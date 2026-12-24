namespace Keel_Main
{
    /// <summary>
    /// 序列化格式的符号、标题与键名单点——跨层共享的字面量归合约层定义（I6）。
    /// 格式规范（符号体系 / 层级 / 保留字符 / 值面）→ design-persist.md。
    /// </summary>
    public static class Format_Keys
    {
        /// <summary>
        /// 标题标识符——行首为该字符即标题行，整行是一个 Key。
        /// </summary>
        public const char Title_Mark = '#';

        /// <summary>
        /// KV 边界——首个该字符切分键与值。
        /// </summary>
        public const char Key_Value_Separator = ':';

        /// <summary>
        /// 多值分隔——一个字段承载多值时的分隔符。
        /// </summary>
        public const char Value_Separator = '|';

        /// <summary>
        /// 行尾。
        /// </summary>
        public const char Line_End = '\n';

        /// <summary>
        /// 版本头标题名。
        /// </summary>
        public const string Version_Head = "Keel";

        /// <summary>
        /// 版本头键：协议版本（Tree 版本的主次两段）。
        /// </summary>
        public const string Protocol_Key = "Protocol";

        /// <summary>
        /// 版本头键：载体种类。
        /// </summary>
        public const string Kind_Key = "Kind";

        /// <summary>
        /// 载体种类：内核参数快照。
        /// </summary>
        public const string Kind_Core_Info = "Core_Info";

        /// <summary>
        /// 载体种类：数据区台账。
        /// </summary>
        public const string Kind_Space_Info = "Space_Info";

        /// <summary>
        /// 载体种类：画面帧。
        /// </summary>
        public const string Kind_Frame_View = "Frame_View";

        /// <summary>
        /// 载体种类：数据区整区包。
        /// </summary>
        public const string Kind_Data_Pack = "Data_Pack";

        /// <summary>
        /// 载体种类：内核探针账本。
        /// </summary>
        public const string Kind_Probe_Log = "Probe_Log";

        /// <summary>
        /// 标题名：内核参数段。
        /// </summary>
        public const string Title_Core = "Core";

        /// <summary>
        /// 标题名：int 数据段。
        /// </summary>
        public const string Title_Space_Int = "Int";

        /// <summary>
        /// 标题名：long 数据段。
        /// </summary>
        public const string Title_Space_Long = "Long";

        /// <summary>
        /// 标题名：bool 数据段。
        /// </summary>
        public const string Title_Space_Bool = "Bool";

        /// <summary>
        /// 标题名：string 数据段。
        /// </summary>
        public const string Title_Space_Str = "Str";

        /// <summary>
        /// 标题名：画面帧头段。
        /// </summary>
        public const string Title_Frame = "Frame";

        /// <summary>
        /// 标题名：包段——整区包头部（快照 / Get_Pack）与 3D 判定烘焙包头（Kind:Collision_Pack）共用。
        /// </summary>
        public const string Title_Pack = "Pack";

        /// <summary>
        /// 标题名：探针账本段。
        /// </summary>
        public const string Title_Probe = "Probe";

        /// <summary>
        /// 键名：帧号（画面帧头段与探针条目头）。
        /// </summary>
        public const string Frame_Index_Key = "Frame_Index";

        /// <summary>
        /// 键名：注册块总数（整区包头部）。
        /// </summary>
        public const string Block_Count_Key = "Block_Count";

        /// <summary>
        /// 键名：账本条目数（探针账本段）。
        /// </summary>
        public const string Entry_Count_Key = "Entry_Count";
        /// <summary>
        /// 载体种类：日志文件。
        /// </summary>
        public const string Kind_Log = "Log";
        /// <summary>
        /// 载体种类：观测通道应答。
        /// </summary>
        public const string Kind_Response = "Response";
        /// <summary>
        /// 载体种类：观测实例卡。
        /// </summary>
        public const string Kind_Obs_Card = "Obs_Card";
        /// <summary>
        /// 载体种类：console 配置。
        /// </summary>
        public const string Kind_Console_Config = "Console_Config";
        /// <summary>
        /// 载体种类：编辑器配置。
        /// </summary>
        public const string Kind_Editor_Config = "Editor_Config";
        /// <summary>
        /// 标题名：日志条目段。
        /// </summary>
        public const string Title_Log = "Log";
        /// <summary>
        /// 标题名：应答载荷段。
        /// </summary>
        public const string Title_Payload = "Payload";
        /// <summary>
        /// 标题名：请求段。
        /// </summary>
        public const string Title_Request = "Request";
        /// <summary>
        /// 标题名：实例卡段。
        /// </summary>
        public const string Title_Card = "Card";
        /// <summary>
        /// 标题名：console 配置段。
        /// </summary>
        public const string Title_Config = "Config";
        /// <summary>
        /// 标题名：编辑器窗口段——每个窗口一段（窗口键与位置尺寸）。
        /// </summary>
        public const string Title_Window = "Window";
        /// <summary>
        /// 标题名：会话结束段——应答块结束哨兵。
        /// </summary>
        public const string Title_End = "End";
        /// <summary>
        /// 键名：请求命令。
        /// </summary>
        public const string Command_Key = "Command";
        /// <summary>
        /// 键名：说明文本（规范不许可注释，说明一律写成 KV）。
        /// </summary>
        public const string Note_Key = "Note";
        /// <summary>
        /// 键名：进程 ID。
        /// </summary>
        public const string Pid_Key = "Pid";
        /// <summary>
        /// 键名：进程名。
        /// </summary>
        public const string Process_Name_Key = "Process_Name";
        /// <summary>
        /// 键名：进程启动时刻（Unix 毫秒）——与 Pid 合判进程身份，防进程 ID 复用。
        /// </summary>
        public const string Start_Time_Ms_Key = "Start_Time_Ms";
        /// <summary>
        /// 键名：通道地址（命名管道名）。
        /// </summary>
        public const string Pipe_Name_Key = "Pipe_Name";
        /// <summary>
        /// 标题名：结果段（应答 / 操作的成败回执）。
        /// </summary>
        public const string Title_Result = "Result";
        /// <summary>
        /// 键名：回执状态。
        /// </summary>
        public const string Status_Key = "Status";
        /// <summary>
        /// 键名：细节说明。
        /// </summary>
        public const string Detail_Key = "Detail";
        /// <summary>
        /// 标题名：观测状态段。
        /// </summary>
        public const string Title_Status = "Status";
        /// <summary>
        /// 键名：观测接入开关。
        /// </summary>
        public const string Enabled_Key = "Enabled";
        /// <summary>
        /// 键名：详细模式开关。
        /// </summary>
        public const string Debug_Key = "Debug";
        /// <summary>
        /// 键名：观测耗时（毫秒）。
        /// </summary>
        public const string Cost_Ms_Key = "Cost_Ms";
        /// <summary>
        /// 载体种类：帧数据文件。
        /// </summary>
        public const string Kind_Frame_Log = "Frame_Log";
        /// <summary>
        /// 载体种类：录像头文件。
        /// </summary>
        public const string Kind_Frame_Head = "Frame_Head";
        /// <summary>
        /// 标题名：录像头段。
        /// </summary>
        public const string Title_Head = "Head";
        /// <summary>
        /// 键名：帧槽（帧落盘行——下标|Owner|Op|Arg_1|Arg_2）。
        /// </summary>
        public const string Slot_Key = "Slot";
        /// <summary>
        /// 键名：轴槽（帧落盘行——下标|值）。
        /// </summary>
        public const string Axis_Key = "Axis";
        /// <summary>
        /// 键名：随机数种子（录像头）。
        /// </summary>
        public const string Seed_Key = "Seed";
        /// <summary>
        /// 键名：逻辑步长（录像头 · 毫秒）。
        /// </summary>
        public const string Step_Ms_Key = "Step_Ms";
        /// <summary>
        /// 键名：事件槽上限（录像头）。
        /// </summary>
        public const string Slot_Max_Key = "Slot_Max";
        /// <summary>
        /// 键名：轴槽数（录像头）。
        /// </summary>
        public const string Axis_Slot_Count_Key = "Axis_Slot_Count";
        /// <summary>
        /// 键名：玩家上限（录像头）。
        /// </summary>
        public const string Player_Max_Key = "Player_Max";
        /// <summary>
        /// 键名：内存保留上限帧数（录像头）。
        /// </summary>
        public const string Pool_Watermark_Key = "Pool_Watermark";
        /// <summary>
        /// 键名：单次回收帧数（录像头）。
        /// </summary>
        public const string Pool_Reclaim_Count_Key = "Pool_Reclaim_Count";
        /// <summary>
        /// 载体种类：运行目录索引文件。
        /// </summary>
        public const string Kind_Run_Index = "Run_Index";
        /// <summary>
        /// 标题名：运行目录索引段。
        /// </summary>
        public const string Title_Index = "Index";
        /// <summary>
        /// 键名：下一个可用运行目录 ID（索引文件）。
        /// </summary>
        public const string Next_Id_Key = "Next_Id";
        /// <summary>
        /// 键名：运行目录条目（索引文件——ID|文件夹名）。
        /// </summary>
        public const string Dir_Key = "Dir";
        /// <summary>
        /// 载体种类：状态快照文件。
        /// </summary>
        public const string Kind_Snapshot = "Snapshot";
        /// <summary>
        /// 标题名：状态快照段（其下为帧号）。
        /// </summary>
        public const string Title_Snapshot = "Snapshot";
        /// <summary>
        /// 标题名：单元清单段——快照内的单元面（每个存活单元一行，键为 <see cref="Unit_Key"/>）。
        /// </summary>
        public const string Title_Units = "Units";
        /// <summary>
        /// 标题名：块规格段——整区包内每个块的「类别 | 登记长度」，复原按它建块补齐。
        /// </summary>
        public const string Title_Blocks = "Blocks";
        /// <summary>
        /// 块类别字符：int。
        /// </summary>
        public const string Block_Kind_Int = "i";
        /// <summary>
        /// 块类别字符：long。
        /// </summary>
        public const string Block_Kind_Long = "l";
        /// <summary>
        /// 块类别字符：bool。
        /// </summary>
        public const string Block_Kind_Bool = "b";
        /// <summary>
        /// 块类别字符：string。
        /// </summary>
        public const string Block_Kind_Str = "s";

        /// <summary>
        /// 标题名：指令注册表段——`Get_Core_Info` 的第三段（每个已登记指令码一行）。
        /// </summary>
        public const string Title_Commands = "Commands";

        /// <summary>
        /// 键名：指令注册表条目数（`#Commands` 段，全集自证）。
        /// </summary>
        public const string Cmd_Count_Key = "Cmd_Count";

        /// <summary>
        /// 键名：指令注册表条目行（`#Commands` 段——`Op|Unit_ID|Unit_Name`）。
        /// </summary>
        public const string Cmd_Key = "Cmd";

        /// <summary>
        /// 键名：单元行（快照 `#Units` 段——`key|Unit_ID|Type_ID|类别`）。
        /// </summary>
        public const string Unit_Key = "Unit";
        /// <summary>
        /// 载体种类：数据集。
        /// </summary>
        public const string Kind_Data_Set = "Data_Set";
        /// <summary>
        /// 标题名：数据集头段。
        /// </summary>
        public const string Title_Data_Set = "DataSet";
        /// <summary>
        /// 标题名：数据集类型段。
        /// </summary>
        public const string Title_Types = "Types";
        /// <summary>
        /// 标题名：数据集参数段。
        /// </summary>
        public const string Title_Params = "Params";
        /// <summary>
        /// 键名：数据集指纹（快照头，校验数据集版本）。
        /// </summary>
        public const string Data_Set_Hash_Key = "Data_Set_Hash";
        /// <summary>
        /// 键名：数据集名称（数据集头段）。
        /// </summary>
        public const string Name_Key = "Name";
        /// <summary>
        /// 载体种类：地图文件。
        /// </summary>
        public const string Kind_Map = "Map";
        /// <summary>
        /// 标题名：地图头段（名称与尺寸参数）。
        /// </summary>
        public const string Title_Map = "Map";
        /// <summary>
        /// 标题名：地形属性段（每行一种地形）。
        /// </summary>
        public const string Title_Terrain = "Terrain";
        /// <summary>
        /// 标题名：二进制数据段——该行之后为格点数据体，不含文本行尾语义。
        /// </summary>
        public const string Title_Binary = "Binary";
        /// <summary>
        /// 键名：地图横向格数。
        /// </summary>
        public const string Size_X_Key = "Size_X";
        /// <summary>
        /// 键名：地图纵向格数。
        /// </summary>
        public const string Size_Y_Key = "Size_Y";
        /// <summary>
        /// 键名：格距（千分位定点）。
        /// </summary>
        public const string Cell_Size_Key = "Cell_Size";
        /// <summary>
        /// 键名：地图指纹（快照头，校验地图版本）。
        /// </summary>
        public const string Map_Hash_Key = "Map_Hash";
        /// <summary>
        /// 顶点高度的存储单位——文件内 int16 一格 = 250 千分位定点（四分之一格）。
        /// </summary>
        public const int Height_Store_Unit = 250;
        /// <summary>
        /// 载体种类：装饰物集合（仅外观层消费）。
        /// </summary>
        public const string Kind_Deco_Set = "Deco_Set";
        /// <summary>
        /// 标题名：装饰物头段（名称）。
        /// </summary>
        public const string Title_Deco = "Deco";
        /// <summary>
        /// 标题名：装饰物类型段（每行一种类型）。
        /// </summary>
        public const string Title_Deco_Types = "Deco_Types";

        /// <summary>
        /// 载体种类：实体数据集（七类共用类型表 · docs/entity-set.md）。
        /// </summary>
        public const string Kind_Entity_Set = "Entity_Set";

        /// <summary>
        /// 标题名：实体数据集头段（名称与类型号水位）。
        /// </summary>
        public const string Title_Entity_Set = "EntitySet";

        /// <summary>
        /// 标题名：资产段（跨类共享资产——资产号:资产键|资源路径）。
        /// </summary>
        public const string Title_Assets = "Assets";

        /// <summary>
        /// 键名：下一个可用类型号（实体数据集头段 · 删除不复用）。
        /// </summary>
        public const string Next_Type_Id_Key = "Next_Type_Id";

        /// <summary>
        /// 载体种类：3D 判定烘焙包（文本头 + 二进制体 · design-3d.md §五 5.7）。
        /// </summary>
        public const string Kind_Collision_Pack = "Collision_Pack";

        /// <summary>
        /// 标题名：3D 判定烘焙包的组表段（每行一个组类型头段）。
        /// </summary>
        public const string Title_Groups = "Groups";

        /// <summary>
        /// 键名：组类型数（烘焙包 `#Groups` 段 · 全集自证）。
        /// </summary>
        public const string Count_Key = "Count";
    }
}
