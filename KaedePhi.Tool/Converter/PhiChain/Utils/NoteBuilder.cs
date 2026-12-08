using KaedePhi.Core.Formats.PhiChain.v6.Model;
using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Common;
using KaedePhi.Tool.Converter.Intermediate;
using IrNoteType = KaedePhi.Core.Primitives.NoteType;
using PhiChainEasingKind = KaedePhi.Core.Formats.PhiChain.v6.Model.EasingKind;
using PhiChainNoteType = KaedePhi.Core.Formats.PhiChain.v6.Model.NoteType;

namespace KaedePhi.Tool.Converter.PhiChain.Utils;

/// <summary>
/// PhiChain 与 IR 音符之间的双向转换工具。
/// </summary>
public static class NoteBuilder
{
    /// <summary>
    /// 将 PhiChain 音符转换为 IR 音符。
    /// </summary>
    /// <param name="src">PhiChain 音符</param>
    /// <returns>IR 音符</returns>
    public static Ir.Note ConvertNote(Note src)
    {
        if (src.Type == PhiChainNoteType.Hold && src.HoldBeat <= new Beat(0))
            throw new FormatException("PhiChain Hold 音符缺少有效的持续拍。");

        var irNote = new Ir.Note
        {
            Above = src.Above,
            StartBeat = new Beat((int[])src.Beat),
            EndBeat = new Beat((int[])src.Beat),
            PositionX = Transform.TransformToIrX(src.X),
            SpeedMultiplier = src.Speed,
            Type = ConvertNoteType(src.Type),
        };

        // Hold 音符需要设置 EndBeat
        if (src.Type == PhiChainNoteType.Hold)
        {
            irNote.EndBeat = new Beat((int[])src.Beat) + new Beat((int[])src.HoldBeat);
        }

        return irNote;
    }

    /// <summary>
    /// 将 IR 音符转换为 PhiChain 音符。
    /// </summary>
    /// <param name="src">IR 音符</param>
    /// <returns>PhiChain 音符</returns>
    public static Note ConvertNote(Ir.Note src)
    {
        var note = new Note
        {
            Above = src.Above,
            Beat = new Beat((int[])src.StartBeat),
            X = Transform.TransformToPhiChainX(src.PositionX),
            Speed = src.SpeedMultiplier,
            Type = ConvertNoteType(src.Type),
        };

        // Hold 音符需要设置 HoldBeat
        if (src.Type == IrNoteType.Hold)
        {
            note.HoldBeat = new Beat((int[])(src.EndBeat - src.StartBeat));
        }

        return note;
    }

    /// <summary>
    /// 将 PhiChain 曲线音符轨道转换为 IR 曲线音符轨道。
    /// </summary>
    /// <param name="src">PhiChain 曲线音符轨道。</param>
    /// <returns>IR 曲线音符轨道。</returns>
    public static Ir.CurveNoteTrack ConvertCurveNoteTrack(CurveNoteTrack src)
    {
        ArgumentNullException.ThrowIfNull(src);
        ArgumentNullException.ThrowIfNull(src.Curve);

        var noteType = ConvertCurveNoteType(src.NoteType);
        ValidateHoldBeat(noteType, src.HoldBeat);

        return new Ir.CurveNoteTrack
        {
            From = src.From,
            To = src.To,
            NoteType = noteType,
            HoldBeat = src.HoldBeat is null ? null : new Beat((int[])src.HoldBeat),
            Density = src.Density,
            Curve = ConvertCurveNoteEasing(src.Curve),
        };
    }

    /// <summary>
    /// 将 IR 曲线音符轨道转换为 PhiChain 曲线音符轨道。
    /// </summary>
    /// <param name="src">IR 曲线音符轨道。</param>
    /// <returns>PhiChain 曲线音符轨道。</returns>
    public static CurveNoteTrack ConvertCurveNoteTrack(Ir.CurveNoteTrack src)
    {
        ArgumentNullException.ThrowIfNull(src);
        ArgumentNullException.ThrowIfNull(src.Curve);

        ValidateHoldBeat(src.NoteType, src.HoldBeat);
        return new CurveNoteTrack
        {
            From = src.From,
            To = src.To,
            NoteType = ConvertCurveNoteType(src.NoteType),
            HoldBeat = src.HoldBeat is null ? null : new Beat((int[])src.HoldBeat),
            Density = src.Density,
            Curve = ConvertCurveNoteEasing(src.Curve),
        };
    }

    /// <summary>
    /// 将单条 PhiChain 曲线音符轨道展开为普通音符。
    /// </summary>
    /// <param name="track">曲线音符轨道。</param>
    /// <param name="fromNote">起始音符。</param>
    /// <param name="toNote">结束音符。</param>
    /// <param name="ct">用于响应取消请求的令牌。</param>
    /// <returns>轨道生成的普通音符列表。</returns>
    public static List<Ir.Note> ExpandCurveNoteTrack(
        CurveNoteTrack track,
        Note fromNote,
        Note toNote,
        CancellationToken ct = default
    )
    {
        var irTrack = ConvertCurveNoteTrack(track);
        irTrack.From = 0;
        irTrack.To = 1;
        var line = new Ir.JudgeLine
        {
            NoteList = [ConvertNote(fromNote), ConvertNote(toNote)],
            CurveNoteTracks = [irTrack],
        };
        return CurveNoteTrackExpander.ExpandNotes(line, ct: ct).Skip(2).ToList();
    }

    /// <summary>
    /// 检查 IR 音符字段是否会被 PhiChain 丢弃，发出警告。
    /// </summary>
    /// <param name="src">IR 音符</param>
    /// <param name="warn">警告回调</param>
    public static void WarnIfUnsupportedNoteFields(Ir.Note src, Action<string>? warn)
    {
        if (warn == null)
            return;

        var defaults = new Ir.Note();
        if (src.Alpha != defaults.Alpha)
            warn($"PhiChain 不支持 Note.Alpha（值={src.Alpha}）");
        if (src.IsFake)
            warn($"PhiChain 不支持 Note.IsFake（值=true）");
        if (Math.Abs(src.WidthRatio - defaults.WidthRatio) > 0.0001f)
            warn($"PhiChain 不支持 Note.WidthRatio（值={src.WidthRatio}）");
        if (Math.Abs(src.JudgeArea - defaults.JudgeArea) > 0.0001f)
            warn($"PhiChain 不支持 Note.JudgeArea（值={src.JudgeArea}）");
        if (Math.Abs(src.VisibleTime - defaults.VisibleTime) > 0.0001f)
            warn($"PhiChain 不支持 Note.VisibleTime（值={src.VisibleTime}）");
        if (Math.Abs(src.YOffset - defaults.YOffset) > 0.0001)
            warn($"PhiChain 不支持 Note.YOffset（值={src.YOffset}）");
        if (
            src.Tint[0] != defaults.Tint[0]
            || src.Tint[1] != defaults.Tint[1]
            || src.Tint[2] != defaults.Tint[2]
        )
            warn($"PhiChain 不支持 Note.Tint（值=[{src.Tint[0]}, {src.Tint[1]}, {src.Tint[2]}]）");
        if (src.HitFxColor != null)
            warn($"PhiChain 不支持 Note.HitFxColor");
        if (src.HitSound != null)
            warn($"PhiChain 不支持 Note.HitSound（值='{src.HitSound}'）");
    }

    /// <summary>
    /// 转换音符类型。
    /// </summary>
    private static IrNoteType ConvertNoteType(PhiChainNoteType src)
    {
        return src switch
        {
            PhiChainNoteType.Tap => IrNoteType.Tap,
            PhiChainNoteType.Drag => IrNoteType.Drag,
            PhiChainNoteType.Hold => IrNoteType.Hold,
            PhiChainNoteType.Flick => IrNoteType.Flick,
            _ => IrNoteType.Tap,
        };
    }

    /// <summary>
    /// 转换音符类型（反向）。
    /// </summary>
    private static PhiChainNoteType ConvertNoteType(IrNoteType src)
    {
        return src switch
        {
            IrNoteType.Tap => PhiChainNoteType.Tap,
            IrNoteType.Drag => PhiChainNoteType.Drag,
            IrNoteType.Hold => PhiChainNoteType.Hold,
            IrNoteType.Flick => PhiChainNoteType.Flick,
            _ => PhiChainNoteType.Tap,
        };
    }

    private static IrNoteType ConvertCurveNoteType(PhiChainNoteType src)
    {
        return src switch
        {
            PhiChainNoteType.Tap => IrNoteType.Tap,
            PhiChainNoteType.Drag => IrNoteType.Drag,
            PhiChainNoteType.Hold => IrNoteType.Hold,
            PhiChainNoteType.Flick => IrNoteType.Flick,
            _ => throw new FormatException(
                string.Format(ToolResources.curve_note_track_type_invalid, src)
            ),
        };
    }

    private static PhiChainNoteType ConvertCurveNoteType(IrNoteType src)
    {
        return src switch
        {
            IrNoteType.Tap => PhiChainNoteType.Tap,
            IrNoteType.Drag => PhiChainNoteType.Drag,
            IrNoteType.Hold => PhiChainNoteType.Hold,
            IrNoteType.Flick => PhiChainNoteType.Flick,
            _ => throw new FormatException(
                string.Format(ToolResources.curve_note_track_type_invalid, src)
            ),
        };
    }

    private static Ir.CurveNoteEasing ConvertCurveNoteEasing(Easing src)
    {
        if (!Enum.IsDefined(typeof(PhiChainEasingKind), src.EasingType))
            throw new FormatException(
                string.Format(ToolResources.curve_note_easing_type_invalid, src.EasingType)
            );

        var target = new Ir.CurveNoteEasing
        {
            Type = src.EasingType switch
            {
                PhiChainEasingKind.Custom => Ir.CurveNoteEasingType.Custom,
                PhiChainEasingKind.Steps => Ir.CurveNoteEasingType.Steps,
                PhiChainEasingKind.Elastic => Ir.CurveNoteEasingType.Elastic,
                _ => Ir.CurveNoteEasingType.Standard,
            },
            EasingNumber =
                src.EasingType is PhiChainEasingKind.Custom
                    or PhiChainEasingKind.Steps
                    or PhiChainEasingKind.Elastic
                    ? 1
                    : EasingConverter.ConvertToIrEasingNumber(src),
            X1 = src.X1,
            Y1 = src.Y1,
            X2 = src.X2,
            Y2 = src.Y2,
            Count = src.Count,
            Omega = src.Omega,
        };
        return target;
    }

    private static Easing ConvertCurveNoteEasing(Ir.CurveNoteEasing src)
    {
        var easingType = src.Type switch
        {
            Ir.CurveNoteEasingType.Standard => GetStandardEasingType(src.EasingNumber),
            Ir.CurveNoteEasingType.Custom => PhiChainEasingKind.Custom,
            Ir.CurveNoteEasingType.Steps => PhiChainEasingKind.Steps,
            Ir.CurveNoteEasingType.Elastic => PhiChainEasingKind.Elastic,
            _ => throw new FormatException(
                string.Format(ToolResources.curve_note_easing_type_invalid, src.Type)
            ),
        };
        return new Easing
        {
            EasingType = easingType,
            X1 = src.X1,
            Y1 = src.Y1,
            X2 = src.X2,
            Y2 = src.Y2,
            Count = src.Count,
            Omega = src.Omega,
        };
    }

    private static PhiChainEasingKind GetStandardEasingType(int easingNumber)
    {
        if (easingNumber is < 1 or > 31)
            throw new FormatException(
                string.Format(ToolResources.curve_note_easing_number_invalid, easingNumber)
            );
        return EasingConverter.ConvertFromIrEasingNumber(easingNumber).EasingType;
    }

    private static void ValidateHoldBeat(IrNoteType noteType, Beat? holdBeat)
    {
        if (noteType == IrNoteType.Hold && (holdBeat is null || holdBeat <= new Beat(0)))
            throw new FormatException(ToolResources.curve_note_track_hold_beat_invalid);
    }
}
