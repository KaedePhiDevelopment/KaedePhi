namespace KaedePhi.Core.Intermediate.Model
{
    /// <summary>
    /// 曲线音符缓动的类型。
    /// </summary>
    public enum CurveNoteEasingType
    {
        /// <summary>
        /// 使用标准缓动编号。
        /// </summary>
        Standard,

        /// <summary>
        /// 使用自定义贝塞尔曲线。
        /// </summary>
        Custom,

        /// <summary>
        /// 使用阶梯缓动。
        /// </summary>
        Steps,

        /// <summary>
        /// 使用弹性缓动。
        /// </summary>
        Elastic,
    }
}
