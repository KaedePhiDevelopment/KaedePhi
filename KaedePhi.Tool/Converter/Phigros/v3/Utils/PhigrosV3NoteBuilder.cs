using System.Numerics;
using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Common;
using IrEventLayer = KaedePhi.Core.Intermediate.Model.Events.EventLayer;
using IrNote = KaedePhi.Core.Intermediate.Model.Note;
using IrSpeedEvent = KaedePhi.Core.Intermediate.Model.Events.Event<float>;
using PhigrosNote = KaedePhi.Core.Formats.Phigros.v3.Model.Note;
using PhigrosNoteType = KaedePhi.Core.Formats.Phigros.v3.Model.NoteType;

namespace KaedePhi.Tool.Converter.Phigros.v3.Utils;

/// <summary>
/// IR 音符到 PhigrosV3 音符的转换工具。
/// </summary>
public static class PhigrosV3NoteBuilder
{
    /// <summary>
    /// 将源数据转换为目标格式的数据。
    /// </summary>
    /// <param name="notes">待转换的音符列表。</param>
    /// <param name="speedEvents">速度事件列表。</param>
    /// <param name="warnLogger">警告日志回调。</param>
    /// <param name="filterFakeNotes">是否过滤伪音符。</param>
    /// <returns>转换或构建得到的结果。</returns>
    public static (List<PhigrosNote> above, List<PhigrosNote> below) ConvertNotes(
        List<IrNote>? notes,
        List<IrSpeedEvent>? speedEvents,
        Action<string>? warnLogger,
        bool filterFakeNotes = false
    ) => ConvertNotes(notes, speedEvents, warnLogger, filterFakeNotes, null, 1f);

    internal static (List<PhigrosNote> above, List<PhigrosNote> below) ConvertNotes(
        List<IrNote>? notes,
        List<IrSpeedEvent>? speedEvents,
        Action<string>? warnLogger,
        bool filterFakeNotes,
        PhigrosV3TimeMapper? timeMapper,
        float bpmFactor,
        int timeScale = 1
    )
    {
        if (notes is not { Count: > 0 })
            return ([], []);

        var above = new List<PhigrosNote>();
        var below = new List<PhigrosNote>();

        foreach (var note in notes)
        {
            if (filterFakeNotes && note.IsFake)
                continue;

            var converted = ConvertNote(
                note,
                speedEvents,
                warnLogger,
                timeMapper,
                bpmFactor,
                timeScale
            );
            if (note.Above)
                above.Add(converted);
            else
                below.Add(converted);
        }

        return (above, below);
    }

    /// <summary>
    /// 将源数据转换为目标格式的数据。
    /// </summary>
    /// <param name="src">源对象</param>
    /// <param name="speedEvents">速度事件列表。</param>
    /// <param name="warnLogger">警告日志回调。</param>
    /// <returns>转换或构建得到的结果。</returns>
    public static PhigrosNote ConvertNote(
        IrNote src,
        List<IrSpeedEvent>? speedEvents,
        Action<string>? warnLogger
    ) => ConvertNote(src, speedEvents, warnLogger, null, 1f);

    internal static PhigrosNote ConvertNote(
        IrNote src,
        List<IrSpeedEvent>? speedEvents,
        Action<string>? warnLogger,
        PhigrosV3TimeMapper? timeMapper,
        float bpmFactor,
        int timeScale = 1
    )
    {
        WarnIfUnsupportedNoteFields(src, warnLogger);

        var startBeat = (double)src.StartBeat;
        var time = timeMapper is null
            ? timeScale == 1
                ? (int)Math.Round(startBeat * 32)
                : GetExactNoteTime(src.StartBeat, timeScale)
            : timeMapper.ToNoteTime(src.StartBeat, bpmFactor);

        var phigrosType = ConvertNoteType(src.Type);

        var holdTime = 0f;
        var speed = src.SpeedMultiplier;

        if (phigrosType == PhigrosNoteType.Hold)
        {
            var endBeat = (double)src.EndBeat;
            holdTime = timeMapper is null
                ? timeScale == 1
                    ? (float)((endBeat - startBeat) * 32)
                    : GetExactHoldTime(src.StartBeat, src.EndBeat, timeScale)
                : timeMapper.ToHoldTime(src.StartBeat, src.EndBeat, bpmFactor);
            speed = GetSpeedAtBeat(speedEvents, endBeat);
        }

        return new PhigrosNote
        {
            Type = phigrosType,
            Time = time,
            PositionX = (float)(src.PositionX / Constants.NotePositionXRatio),
            HoldTime = holdTime,
            Speed = speed,
        };
    }

    internal static int GetRequiredTimeScale(Beat beat)
    {
        var denominator = beat[2];
        var numerator = ((BigInteger)beat[0] * denominator + beat[1]) * 32;
        var divisor = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
        return (int)(denominator / divisor);
    }

    internal static int GetRequiredTimeScale(IrNote note)
    {
        var scale = GetRequiredTimeScale(note.StartBeat);
        if (note.Type == NoteType.Hold)
            scale = LeastCommonMultiple(scale, GetRequiredTimeScale(note.EndBeat));
        return scale;
    }

    private static int GetExactNoteTime(Beat beat, int timeScale)
    {
        var time = GetExactScaledTime(beat, timeScale);
        return time < int.MinValue || time > int.MaxValue
            ? throw new FormatException("Phigros 音符时间超出可编码范围。")
            : (int)time;
    }

    private static float GetExactHoldTime(Beat startBeat, Beat endBeat, int timeScale)
    {
        var holdTime =
            GetExactScaledTime(endBeat, timeScale) - GetExactScaledTime(startBeat, timeScale);
        var encoded = (float)holdTime;
        if (
            !float.IsFinite(encoded)
            || new BigInteger((double)encoded) != holdTime
        )
            throw new FormatException("Phigros Hold 音符持续时间无法精确编码。");
        return encoded;
    }

    private static BigInteger GetExactScaledTime(Beat beat, int timeScale)
    {
        if (timeScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(timeScale));

        var denominator = beat[2];
        var numerator = ((BigInteger)beat[0] * denominator + beat[1]) * 32 * timeScale;
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        if (!remainder.IsZero)
            throw new FormatException("Phigros 音符时间无法按目标 BPM 精确编码。");
        return quotient;
    }

    internal static int LeastCommonMultiple(int left, int right)
    {
        var divisor = BigInteger.GreatestCommonDivisor(left, right);
        var result = (BigInteger)left / divisor * right;
        return result > int.MaxValue
            ? throw new FormatException("PhigrosV3 判定线目标 BPM 超出可编码范围。")
            : (int)result;
    }

    private static float GetSpeedAtBeat(List<IrSpeedEvent>? speedEvents, double beat)
    {
        if (speedEvents is not { Count: > 0 })
            return 1f;

        var beatObj = new Beat(beat);
        if (beatObj < speedEvents[0].StartBeat)
            return 1f;

        var speed = IrEventLayer.GetValueAtBeat(speedEvents, beatObj);
        return (float)(speed / Constants.SpeedValueRatio);
    }

    /// <summary>
    /// 将源数据转换为目标格式的数据。
    /// </summary>
    /// <param name="type">音符类型。</param>
    /// <returns>转换或构建得到的结果。</returns>
    public static PhigrosNoteType ConvertNoteType(NoteType type) =>
        type switch
        {
            NoteType.Tap => PhigrosNoteType.Tap,
            NoteType.Hold => PhigrosNoteType.Hold,
            NoteType.Flick => PhigrosNoteType.Flick,
            NoteType.Drag => PhigrosNoteType.Drag,
            _ => PhigrosNoteType.Tap,
        };

    private static void WarnIfUnsupportedNoteFields(IrNote src, Action<string>? warnLogger)
    {
        if (src.Alpha != 255)
            Warn($"PhigrosV3 不支持 Note.Alpha（值={src.Alpha}）");
        if (Math.Abs(src.JudgeArea - 1f) > Constants.FloatEpsilon)
            Warn($"PhigrosV3 不支持 Note.JudgeArea（值={src.JudgeArea}）");
        if (Math.Abs(src.VisibleTime - 999999f) > Constants.FloatEpsilon)
            Warn($"PhigrosV3 不支持 Note.VisibleTime（值={src.VisibleTime}）");
        if (Math.Abs(src.YOffset) > Constants.FloatEpsilon)
            Warn($"PhigrosV3 不支持 Note.YOffset（值={src.YOffset}）");
        if (!IsDefaultTint(src.Tint))
            Warn($"PhigrosV3 不支持 Note.Tint（值='[{string.Join(", ", src.Tint)}]'）");
        if (src.HitFxColor != null)
            Warn($"PhigrosV3 不支持 Note.HitFxColor（值='[{string.Join(", ", src.HitFxColor)}]'）");
        if (!string.IsNullOrWhiteSpace(src.HitSound))
            Warn($"PhigrosV3 不支持 Note.HitSound（值='{src.HitSound}'）");
        if (src.IsFake)
            Warn($"PhigrosV3 不支持 Note.IsFake（值={src.IsFake}）");
        if (Math.Abs(src.WidthRatio - 1f) > Constants.FloatEpsilon)
            Warn($"PhigrosV3 不支持 Note.WidthRatio（值={src.WidthRatio}）");
        return;
        void Warn(string message) => warnLogger?.Invoke(message);
    }

    private static bool IsDefaultTint(byte[]? tint) => tint is [255, 255, 255];
}
