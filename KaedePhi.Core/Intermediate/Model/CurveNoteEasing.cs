namespace KaedePhi.Core.Intermediate.Model
{
    /// <summary>
    /// 表示曲线音符使用的缓动参数。
    /// </summary>
    public sealed class CurveNoteEasing
    {
        /// <summary>
        /// 缓动类型。
        /// </summary>
        public CurveNoteEasingType Type { get; set; } = CurveNoteEasingType.Standard;

        /// <summary>
        /// 标准缓动编号，范围为 1 到 31。
        /// </summary>
        public int EasingNumber { get; set; } = 1;

        /// <summary>
        /// 自定义贝塞尔曲线的第一个控制点横坐标。
        /// </summary>
        public float X1 { get; set; }

        /// <summary>
        /// 自定义贝塞尔曲线的第一个控制点纵坐标。
        /// </summary>
        public float Y1 { get; set; }

        /// <summary>
        /// 自定义贝塞尔曲线的第二个控制点横坐标。
        /// </summary>
        public float X2 { get; set; }

        /// <summary>
        /// 自定义贝塞尔曲线的第二个控制点纵坐标。
        /// </summary>
        public float Y2 { get; set; }

        /// <summary>
        /// 阶梯缓动的阶梯数量。
        /// </summary>
        public int Count { get; set; }

        /// <summary>
        /// 弹性缓动的角频率。
        /// </summary>
        public float Omega { get; set; }

        /// <summary>
        /// 创建当前缓动参数的深克隆副本。
        /// </summary>
        /// <returns>缓动参数副本。</returns>
        public CurveNoteEasing Clone()
        {
            return new CurveNoteEasing
            {
                Type = Type,
                EasingNumber = EasingNumber,
                X1 = X1,
                Y1 = Y1,
                X2 = X2,
                Y2 = Y2,
                Count = Count,
                Omega = Omega,
            };
        }
    }
}
