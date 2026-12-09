using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Converter.Intermediate;
using KaedePhi.Tool.Converter.RePhiEdit.Model;

namespace KaedePhi.Tool.Converter.RePhiEdit.Utils;

/// <summary>
/// 用于构建判定线数据的工具类。
/// </summary>
public static class JudgeLineBuilder
{
    /// <summary>
    /// 转换RePhiEdit的JudgeLine到KaedePhi的JudgeLine
    /// </summary>
    /// <param name="src"></param>
    /// <returns></returns>
    public static Ir.JudgeLine ConvertJudgeLine(Rpe.JudgeLine src) =>
        new()
        {
            Name = src.Name,
            Texture = src.Texture,
            Anchor = (float[])src.Anchor.Clone(),
            Father = src.Father,
            IsCover = src.IsCover,
            ZOrder = src.ZOrder,
            Group = src.Group,
            AttachUi = src.AttachUi.HasValue ? (AttachUi?)(int)src.AttachUi.Value : null,
            IsGif = src.IsGif,
            BpmFactor = src.BpmFactor,
            RotateWithFather = src.RotateWithFather,
            NoteList = src.Notes is not null ? src.Notes.ConvertAll(NoteBuilder.ConvertNote) : [],
            EventLayers = src.EventLayers.ConvertAll(EventLayerBuilder.ConvertEventLayer),
            ExtendedLayer =
                EventLayerBuilder.ConvertExtendLayer(src.Extended) ?? new IrEvents.ExtendLayer(),
            PositionControls = src.PositionControls.ConvertAll(ControlBuilder.ConvertXControl),
            AlphaControls = src.AlphaControls.ConvertAll(ControlBuilder.ConvertAlphaControl),
            SizeControls = src.SizeControls.ConvertAll(ControlBuilder.ConvertSizeControl),
            SkewControls = src.SkewControls.ConvertAll(ControlBuilder.ConvertSkewControl),
            YControls = src.YControls.ConvertAll(ControlBuilder.ConvertYControl),
        };

    /// <summary>
    /// 将 IR 判定线转换为 RePhiEdit 判定线。
    /// </summary>
    /// <param name="src">IR 判定线。</param>
    /// <param name="options">切割选项。</param>
    /// <returns>转换后的 RePhiEdit 判定线。</returns>
    public static Rpe.JudgeLine ConvertJudgeLine(
        Ir.JudgeLine src,
        ConvertOption.CuttingOptions options
    ) => ConvertJudgeLine(src, options, default, null);

    /// <summary>
    /// 将 IR 判定线转换为 RePhiEdit 判定线，并展开目标格式不支持的曲线音符轨道。
    /// </summary>
    /// <param name="src">源对象</param>
    /// <param name="options">处理配置</param>
    /// <param name="ct">用于响应取消请求的令牌。</param>
    /// <param name="warn">展开曲线音符轨道时使用的告警回调。</param>
    /// <returns>转换或构建得到的结果。</returns>
    public static Rpe.JudgeLine ConvertJudgeLine(
        Ir.JudgeLine src,
        ConvertOption.CuttingOptions options,
        CancellationToken ct,
        Action<string>? warn
    ) =>
        new()
        {
            Name = src.Name,
            Texture = src.Texture,
            Anchor = (float[])src.Anchor.Clone(),
            Father = src.Father,
            IsCover = src.IsCover,
            ZOrder = src.ZOrder,
            Group = src.Group,
            AttachUi = src.AttachUi.HasValue ? (AttachUi?)(int)src.AttachUi.Value : null,
            IsGif = src.IsGif,
            BpmFactor = src.BpmFactor,
            RotateWithFather = src.RotateWithFather,
            Notes = CurveNoteTrackExpander
                .ExpandNotes(src, warn, ct)
                .ConvertAll(NoteBuilder.ConvertNote),
            EventLayers = src.EventLayers.ConvertAll(r =>
                EventLayerBuilder.ConvertEventLayer(r, options)
            ),
            Extended =
                EventLayerBuilder.ConvertExtendLayer(src.ExtendedLayer, options)
                ?? new RpeEvents.ExtendLayer(),
            PositionControls = src.PositionControls.ConvertAll(ControlBuilder.ConvertXControl),
            AlphaControls = src.AlphaControls.ConvertAll(ControlBuilder.ConvertAlphaControl),
            SizeControls = src.SizeControls.ConvertAll(ControlBuilder.ConvertSizeControl),
            SkewControls = src.SkewControls.ConvertAll(ControlBuilder.ConvertSkewControl),
            YControls = src.YControls.ConvertAll(ControlBuilder.ConvertYControl),
        };
}
