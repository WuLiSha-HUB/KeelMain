namespace Keel_Main
{
    /// <summary>
    /// 数据集契约——外部静态数据的只读查询面（数据三类划分的「静态」层 → design-data.md §十）。
    /// 装配期加载、进程内共享、不进快照；热路径走下标直取，冷路径走字符串键。
    /// 下标（类型 / 参数）只在本进程内有效，**不进快照、不跨版本引用**。
    /// </summary>
    public interface I_Data_Set
    {
        /// <summary>
        /// 数据指纹——加载内容按加载顺序累积的稳定哈希；快照头据此校验数据集版本。
        /// </summary>
        string Hash
        {
            get;
        }

        /// <summary>
        /// 已加载类型总数——全部数据包合并后的数量。
        /// </summary>
        int Type_Count
        {
            get;
        }

        /// <summary>
        /// 按类型键查类型下标。
        /// </summary>
        /// <param name="type_key">类型键（下划线分段）。</param>
        /// <returns>类型下标（1 起）；未找到返回 0。</returns>
        int Find_Type(string type_key);

        /// <summary>
        /// 取类型键。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>类型键；下标无效返回空串并出声。</returns>
        string Get_Type_Key(int type_index);

        /// <summary>
        /// 取该类型的行为类键——装配层据此在会话注册表中校验实现存在。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>单元类型键；下标无效返回空串并出声。</returns>
        string Get_Unit_Key(int type_index);

        /// <summary>
        /// 取该类型所属的单元类别。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>类别（Cats / Dogs / State / Modal）；下标无效返回空串并出声。</returns>
        string Get_Category(int type_index);

        /// <summary>
        /// 取该类型的参数个数。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>参数个数；下标无效返回 0 并出声。</returns>
        int Get_Param_Count(int type_index);

        /// <summary>
        /// 取参数键。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数键；越界返回空串并出声。</returns>
        string Get_Param_Key(int type_index, int param_index);

        /// <summary>
        /// 取参数的类型字符。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>类型字符（i / l / b / s）；越界返回空字符并出声。</returns>
        char Get_Param_Kind(int type_index, int param_index);

        /// <summary>
        /// 按参数键查参数下标。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>参数下标（1 起）；未找到返回 0。</returns>
        int Find_Param(int type_index, string param_key);

        /// <summary>
        /// 取 long 型参数值——热路径入口（`i` / `l` 两类共用）。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回 0 并出声。</returns>
        long Get_Long_At(int type_index, int param_index);

        /// <summary>
        /// 取 bool 型参数值。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回 false 并出声。</returns>
        bool Get_Bool_At(int type_index, int param_index);

        /// <summary>
        /// 取字符串参数值。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回空串并出声。</returns>
        string Get_Str_At(int type_index, int param_index);
    }
}
