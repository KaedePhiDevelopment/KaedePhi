using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Common;
using KaedePhi.Tool.Converter.PhiEdit.Model;
using KaedePhi.Tool.Converter.Intermediate;
using KaedePhi.Tool.JudgeLine;
using KaedePhi.Tool.JudgeLine.Intermediate;
using KaedePhi.Tool.Layer.Intermediate;
using ExtendLayer = KaedePhi.Core.Intermediate.Model.Events.ExtendLayer;
using IrJudgeLine = KaedePhi.Core.Intermediate.Model.JudgeLine;

namespace KaedePhi.Tool.Converter.PhiEdit.Utils;

/// <summary>
/// IR 判定线到 PE 判定线的构建器。
/// </summary>
public class PhiEditJudgeLineBuilder
{
    private readonly IrToPhiEditConvertOptions _options;
    private readonly LineEventBuilder _eventBuilder;
    private readonly LayerProcessor _layerProcessor = new();
    private readonly Action<string>? _warnLogger;
    private readonly CancellationToken _ct;

    /// <summary>
    /// 初始化 PhiEdit 判定线构建器。
    /// </summary>
    /// <param name="options">处理配置</param>
    /// <param name="warnLogger">警告日志回调。</param>
    public PhiEditJudgeLineBuilder(
        IrToPhiEditConvertOptions options,
        Action<string>? warnLogger
    )
        : this(options, warnLogger, default) { }

    /// <summary>
    /// 初始化 PhiEdit 判定线构建器。
    /// </summary>
    /// <param name="options">处理配置</param>
    /// <param name="warnLogger">警告日志回调。</param>
    /// <param name="ct">用于响应取消请求的令牌。</param>
    public PhiEditJudgeLineBuilder(
        IrToPhiEditConvertOptions options,
        Action<string>? warnLogger,
        CancellationToken ct
    )
    {
        _options = options;
        _eventBuilder = new LineEventBuilder(options, warnLogger);
        _warnLogger = warnLogger;
        _ct = ct;
    }

    /// <summary>
    /// 转换单条判定线，并在转换前记录 PE 不支持字段的告警。
    /// </summary>
    /// <param name="src">待转换的 IR 判定线</param>
    /// <param name="allLine">用于解除父子绑定的原始判定线列表</param>
    /// <returns>转换后的 PE 判定线；匹配过滤条件时返回空值</returns>
    public Pe.JudgeLine? ConvertJudgeLine(IrJudgeLine src, List<IrJudgeLine> allLine)
    {
        WarnIfUnsupportedJudgeLineFields(src);

        if (
            (
                _options.LineFilter.RemoveTextureLine
                && !string.Equals(
                    src.Texture,
                    CoreConstants.DefaultTexture,
                    StringComparison.Ordinal
                )
            ) || (_options.LineFilter.RemoveAttachUiLine && src.AttachUi.HasValue)
        )
            return null;

        var trueSrc = src;
        var pe = new Pe.JudgeLine
        {
            NoteList = CurveNoteTrackExpander
                .ExpandNotes(trueSrc, _warnLogger, _ct)
                .ConvertAll(n => NoteBuilder.ConvertNote(n, _warnLogger)),
        };

        if (trueSrc.Father != -1)
        {
            IJudgeLineUnbindService<IrJudgeLine> unbinder = new JudgeLineUnbinder();
            trueSrc = unbinder.Unbind(
                trueSrc,
                line => line.Father >= 0 ? allLine[line.Father] : null,
                new JudgeLineUnbindOptions
                {
                    SamplingMode = _options.FatherLineUnbind.ClassicMode
                        ? JudgeLineUnbindSamplingMode.EqualSpacing
                        : JudgeLineUnbindSamplingMode.Adaptive,
                    Precision = _options.FatherLineUnbind.Precision,
                    Tolerance = _options.FatherLineUnbind.Tolerance,
                    MergeTolerance = _options.FatherLineUnbind.MergeTolerance,
                }
            );

            if (_options.FatherLineUnbind is { ClassicMode: true, Compress: true })
            {
                foreach (var layer in trueSrc.EventLayers)
                    _layerProcessor.LayerEventsCompress(layer, _options.FatherLineUnbind.Tolerance);
            }
        }

        _eventBuilder.ConvertLineEvents(pe, trueSrc.EventLayers);
        if (pe.AlphaEvents.Count == 0 && pe.AlphaFrames.Count == 0)
            pe.AlphaFrames.Add(new Pe.Frame());

        return pe;
    }

    /// <summary>
    /// 检查判定线中 PE 不支持字段是否出现非默认值，并逐项告警。
    /// </summary>
    private void WarnIfUnsupportedJudgeLineFields(IrJudgeLine src)
    {
        var textureRemoveHint = _options.LineFilter.RemoveTextureLine
            ? "，判定线将被自动移除。"
            : "。";
        var attachUiRemoveHint = _options.LineFilter.RemoveAttachUiLine
            ? "，判定线将被自动移除。"
            : "。";

        if (!string.Equals(src.Texture, CoreConstants.DefaultTexture, StringComparison.Ordinal))
            Warn($"PE 不支持 JudgeLine.Texture（值='{src.Texture}'），{textureRemoveHint}");
        if (!IsDefaultAnchor(src.Anchor))
            Warn($"PE 不支持 JudgeLine.Anchor（值='[{string.Join(", ", src.Anchor)}]'）");
        if (src.Father != -1)
            Warn($"PE 不支持 JudgeLine.Father（值={src.Father}），将自动解除父子绑定");
        if (!src.IsCover)
            Warn($"PE 不支持 JudgeLine.IsCover（值={src.IsCover}）");
        if (src.ZOrder != 0)
            Warn($"PE 不支持 JudgeLine.ZOrder（值={src.ZOrder}）");
        if (src.AttachUi.HasValue)
            Warn(
                $"PE 不支持 JudgeLine.AttachUi（值={(int)src.AttachUi.Value}）{attachUiRemoveHint}"
            );
        if (src.IsGif)
            Warn($"PE 不支持 JudgeLine.IsGif（值={src.IsGif}）");
        if (src.Group != 0)
            Warn(
                string.Format(
                    ToolResources.ir_judge_line_group_unsupported,
                    "PE",
                    src.Group
                )
            );
        if (Math.Abs(src.BpmFactor - 1f) > Constants.FloatEpsilon)
            Warn($"PE 不支持 JudgeLine.BpmFactor（值={src.BpmFactor}）");

        WarnIfUnsupportedControlFields(src);
    }

    /// <summary>
    /// 检查判定线中 PE 不支持的控件字段，并逐项告警。
    /// </summary>
    private void WarnIfUnsupportedControlFields(IrJudgeLine src)
    {
        if (HasNonDefaultExtendLayer(src.ExtendedLayer))
            Warn("PE 不支持 JudgeLine.Extended（包含非默认数据）");
        if (!ControlDefaultChecker.IsDefaultControls(src.PositionControls))
            Warn("PE 不支持 JudgeLine.PositionControls（包含非默认数据）");
        if (!ControlDefaultChecker.IsDefaultControls(src.AlphaControls))
            Warn("PE 不支持 JudgeLine.AlphaControls（包含非默认数据）");
        if (!ControlDefaultChecker.IsDefaultControls(src.SizeControls))
            Warn("PE 不支持 JudgeLine.SizeControls（包含非默认数据）");
        if (!ControlDefaultChecker.IsDefaultControls(src.SkewControls))
            Warn("PE 不支持 JudgeLine.SkewControls（包含非默认数据）");
        if (!ControlDefaultChecker.IsDefaultControls(src.YControls))
            Warn("PE 不支持 JudgeLine.YControls（包含非默认数据）");
    }

    private static bool HasNonDefaultExtendLayer(ExtendLayer? layer) =>
        layer != null
        && (
            layer.ColorEvents?.Count > 0
            || layer.ScaleXEvents?.Count > 0
            || layer.ScaleYEvents?.Count > 0
            || layer.TextEvents?.Count > 0
            || layer.PaintEvents?.Count > 0
            || layer.GifEvents?.Count > 0
        );

    private static bool IsDefaultAnchor(float[]? anchor) =>
        anchor is { Length: 2 }
        && Math.Abs(anchor[0] - 0.5f) <= Constants.FloatEpsilon
        && Math.Abs(anchor[1] - 0.5f) <= Constants.FloatEpsilon;

    private void Warn(string message) => _warnLogger?.Invoke(message);
}
