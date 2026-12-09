using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KaedePhi.Core.Primitives;

namespace KaedePhi.Core.Intermediate.Model
{
    /// <summary>
    /// 用于内部跨格式转换的谱面中间表示（IR），也可供开发者直接使用和扩展。
    /// </summary>
    public partial class Chart
    {
        /// <summary>
        /// 坐标系边界
        /// </summary>
        public static CoordinateSystem CoordinateSystem { get; } =
            new()
            {
                MaxX = 1f,
                MinX = -1f,
                MaxY = 1f,
                MinY = -1f,
                ClockwiseRotation = false,
            };

        /// <summary>
        /// BPM列表
        /// </summary>
        public List<BpmItem> BpmList { get; set; } = new();

        /// <summary>
        /// 元数据
        /// </summary>
        public Meta Meta { get; set; } = new();

        /// <summary>
        /// 判定线列表
        /// </summary>
        [AllowNull] // 无法避免用户向List自行添加null；无法避免Json反序列化时将null转换为List<JudgeLine>中的null元素
        public List<JudgeLine> JudgeLineList { get; set; } = new();

        /// <summary>
        /// 噪域列表。
        /// </summary>
        [AllowNull] // 无法避免用户向List自行添加null；无法避免Json反序列化时将null转换为List<BlockArea>中的null元素
        public List<BlockArea> BlockAreaList { get; set; } = new();
    }
}
