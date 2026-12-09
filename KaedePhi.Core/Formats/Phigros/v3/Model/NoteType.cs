namespace KaedePhi.Core.Formats.Phigros.v3.Model
{
    /// <summary>
    /// 定义谱面中音符的类型。
    /// </summary>
    public enum NoteType
    {
        /// <summary>
        /// 表示点击音符。
        /// </summary>
        Tap = 1,

        /// <summary>
        /// 表示拖动音符。
        /// </summary>
        Drag = 2,

        /// <summary>
        /// 表示长按音符。
        /// </summary>
        Hold = 3,

        /// <summary>
        /// 表示滑动音符。
        /// </summary>
        Flick = 4,
    }
}