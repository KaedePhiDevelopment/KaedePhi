using KaedePhi.Core.Primitives;

namespace KaedePhi.Core.Intermediate.Model
{
    /// <summary>
    /// 表示一条在两个音符之间生成曲线音符的轨道。
    /// </summary>
    public sealed class CurveNoteTrack
    {
        /// <summary>
        /// 起始音符在判定线音符列表中的索引。
        /// </summary>
        public int From { get; set; }

        /// <summary>
        /// 结束音符在判定线音符列表中的索引。
        /// </summary>
        public int To { get; set; }

        /// <summary>
        /// 轨道生成的音符类型。
        /// </summary>
        public NoteType NoteType { get; set; } = NoteType.Drag;

        /// <summary>
        /// 长按音符的持续拍数。
        /// </summary>
        public Beat? HoldBeat { get; set; }

        /// <summary>
        /// 轨道每拍生成的音符数量。
        /// </summary>
        public uint Density { get; set; } = 16;

        /// <summary>
        /// 轨道位置插值使用的缓动参数。
        /// </summary>
        public CurveNoteEasing Curve { get; set; } = new();

        /// <summary>
        /// 创建当前轨道的深克隆副本。
        /// </summary>
        /// <returns>轨道副本。</returns>
        public CurveNoteTrack Clone()
        {
            return new CurveNoteTrack
            {
                From = From,
                To = To,
                NoteType = NoteType,
                HoldBeat = HoldBeat is null ? null : new Beat((int[])HoldBeat),
                Density = Density,
                Curve = Curve.Clone(),
            };
        }
    }
}
