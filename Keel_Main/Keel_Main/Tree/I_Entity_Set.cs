namespace Keel_Main
{
    /// <summary>
    /// 实体类别——七类游戏对象的唯一分类（`docs/entity-set.md` §一）。
    /// 判据四问（有坐标 / 有实体 / 接受指令 / 进空间）唯一确定，类间互斥且穷尽。
    /// </summary>
    public enum Entity_Category
    {
        /// <summary>
        /// 装饰物——有坐标、无实体（不占 `Entity_ID`）、仅外观层消费。
        /// </summary>
        Deco = 0,

        /// <summary>
        /// 可破坏物——有坐标、有实体、可被选中 / 攻击、不接受指令。
        /// </summary>
        Breakable = 1,

        /// <summary>
        /// 可控单位——有坐标、有实体、接受指令。
        /// </summary>
        Pawn = 2,

        /// <summary>
        /// 投射物——有坐标、有实体、不被选中、不阻挡。
        /// </summary>
        Projectile = 3,

        /// <summary>
        /// 物品——有坐标（地面态）、有实体；只持坐标与索引，数值变动归 buff。
        /// </summary>
        Item = 4,

        /// <summary>
        /// 技能——无世界坐标、有实体（记剩余 CD）；外观挂宿主槽位。
        /// </summary>
        Skill = 5,

        /// <summary>
        /// buff——无世界坐标、有实体（记数值与剩余时长）；一切数值变动的唯一来源。
        /// </summary>
        Buff = 6
    }

    /// <summary>
    /// 实体数据集契约——`Kind:Entity_Set` 的只读查询面（静态层，装配期装载、不进快照）。
    /// 类型表是七类共用的唯一真相：`deco` 实例按类型号引用它，六类实体按类型号取模板参数。
    /// 消费方：编辑器的 Core（装载与校验）与将来的实体服务装配层。
    /// </summary>
    public interface I_Entity_Set
    {
        /// <summary>
        /// 类型数——`#Types` 段条目数。
        /// </summary>
        int Type_Count
        {
            get;
        }

        /// <summary>
        /// 资产数——`#Assets` 段条目数。
        /// </summary>
        int Asset_Count
        {
            get;
        }

        /// <summary>
        /// 下一个可用类型号（水位）——删除不复用；见 `docs/entity-set.md` §二「类型号规则」。
        /// </summary>
        int Next_Type_Id
        {
            get;
        }

        /// <summary>
        /// 数据集指纹——文件全内容按 FNV-1a 64 累积的十六进制串。
        /// </summary>
        string Hash
        {
            get;
        }

        /// <summary>
        /// 最近一次装载诊断——失败原因或告警（如水位推定）；完全干净时为空串。
        /// </summary>
        string Last_Error
        {
            get;
        }

        /// <summary>
        /// 按类型键取类型号——未命中返回 0（查询不命中是正常态，不出声）。
        /// </summary>
        /// <param name="type_key">类型键。</param>
        /// <returns>类型号；未命中为 0。</returns>
        int Find_Type(string type_key);

        /// <summary>
        /// 取类型键。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类型键；编号无效返回空串。</returns>
        string Get_Type_Key(int type_id);

        /// <summary>
        /// 取类别。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类别；编号无效返回 <see cref="Entity_Category.Deco"/>（调用方须先判编号）。</returns>
        Entity_Category Get_Category(int type_id);

        /// <summary>
        /// 取资产号。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>资产号（0 = 无资产）；编号无效返回 0。</returns>
        int Get_Asset_Id(int type_id);

        /// <summary>
        /// 按序号取资产号——供 `dump` 遍历资产表（资产号不保证连续）。
        /// </summary>
        /// <param name="index">资产序号（0 起，文件顺序）。</param>
        /// <returns>资产号；越界返回 0。</returns>
        int Get_Asset_Id_At(int index);

        /// <summary>
        /// 取资产键。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资产键；编号无效返回空串。</returns>
        string Get_Asset_Key(int asset_id);

        /// <summary>
        /// 取资产资源路径（`res://` 形态；空串 = 无资产，走占位几何）。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资源路径；编号无效返回空串。</returns>
        string Get_Asset_Path(int asset_id);

        /// <summary>
        /// 取类型的参数个数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>参数个数；编号无效返回 0。</returns>
        int Get_Param_Count(int type_id);

        /// <summary>
        /// 按序号取参数键——供 `list` / `dump` 遍历。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="index">参数序号（0 起，文件顺序）。</param>
        /// <returns>参数键；越界返回空串。</returns>
        string Get_Param_Key(int type_id, int index);

        /// <summary>
        /// 按序号取参数类型字符——供 `list` / `dump` 选择取值入口。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="index">参数序号（0 起，文件顺序）。</param>
        /// <returns>类型字符（`l` / `i` / `b` / `s`）；越界返回空串。</returns>
        string Get_Param_Kind(int type_id, int index);

        /// <summary>
        /// 参数是否存在。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>存在返回 true。</returns>
        bool Has_Param(int type_id, string param_key);

        /// <summary>
        /// 取 long 参数——未命中或类型字符不符时返回 0 并出声（不静默回落）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        long Get_Long(int type_id, string param_key);

        /// <summary>
        /// 取 int 参数——未命中或类型字符不符时返回 0 并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        int Get_Int(int type_id, string param_key);

        /// <summary>
        /// 取 bool 参数——未命中或类型字符不符时返回 false 并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        bool Get_Bool(int type_id, string param_key);

        /// <summary>
        /// 取 string 参数——未命中或类型字符不符时返回空串并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        string Get_Str(int type_id, string param_key);
    }
}
