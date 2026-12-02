namespace Keel_Console
{
    /// <summary>
    /// 画面帧行——一个单元 View 段内的一条键值：段名 / 键 / 值。
    /// </summary>
    internal struct KC_Frame_Row
    {
        /// <summary>
        /// 段名——画面帧标题原文（去标题标识符），如 Frame / state.world / tg.dogs.entity。
        /// </summary>
        public string Section;

        /// <summary>
        /// 段内键名。
        /// </summary>
        public string Key;

        /// <summary>
        /// 段内值文本（多值串原样）。
        /// </summary>
        public string Value;
    }
}
