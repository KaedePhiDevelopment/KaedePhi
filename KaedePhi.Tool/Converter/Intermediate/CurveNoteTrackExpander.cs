using KaedePhi.Core.Primitives;
using KaedePhi.Core.Primitives.Mathematics;
using KaedePhi.Tool.Common;

namespace KaedePhi.Tool.Converter.Intermediate;

/// <summary>
/// 将 IR 曲线音符轨道展开为普通音符。
/// </summary>
public static class CurveNoteTrackExpander
{
    private const uint MaximumCurveDensity = 4096;
    private const int MaximumExpandedNotes = 1_000_000;

    /// <summary>
    /// 为不支持曲线音符轨道的目标格式生成普通音符列表。
    /// </summary>
    /// <param name="line">包含曲线音符轨道的 IR 判定线。</param>
    /// <param name="warn">展开曲线音符轨道时使用的告警回调。</param>
    /// <param name="ct">用于响应取消请求的令牌。</param>
    /// <returns>包含原有音符和展开音符的列表。</returns>
    public static List<Ir.Note> ExpandNotes(Ir.JudgeLine line,
        Action<string>? warn = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(line.NoteList);
        ArgumentNullException.ThrowIfNull(line.CurveNoteTracks);

        var notes = new List<Ir.Note>(line.NoteList);
        if (line.CurveNoteTracks.Count == 0)
            return notes;

        foreach (var track in line.CurveNoteTracks)
        {
            ct.ThrowIfCancellationRequested();
            if (track is null)
                throw new FormatException(ToolResources.curve_note_track_null_item);
            var (fromNote, toNote) = GetTrackEndpoints(line, track);
            notes.AddRange(ExpandTrack(track, fromNote, toNote, ct));
        }

        warn?.Invoke(ToolResources.curve_note_track_unsupported_export);
        return notes;
    }

    internal static double GetMaximumGeneratedHoldEndBeat(
        Ir.JudgeLine line,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(line.NoteList);
        ArgumentNullException.ThrowIfNull(line.CurveNoteTracks);

        var maximumEndBeat = 0d;
        foreach (var track in line.CurveNoteTracks)
        {
            ct.ThrowIfCancellationRequested();
            if (track is null || track.NoteType != NoteType.Hold)
                continue;

            var (fromNote, toNote) = GetTrackEndpoints(line, track);
            var density = ValidateTrack(track);
            var startBeat = (double)fromNote.StartBeat;
            var endBeat = (double)toNote.StartBeat;
            if (endBeat <= startBeat)
                continue;

            var step = 1d / density;
            var sampleIndex = 1;
            var beat = startBeat + step;
            var generatedCount = 0;
            while (beat < endBeat)
            {
                ct.ThrowIfCancellationRequested();
                if (generatedCount >= MaximumExpandedNotes)
                    throw new FormatException(
                        string.Format(
                            ToolResources.curve_note_track_expansion_limit,
                            MaximumExpandedNotes
                        )
                    );

                var noteBeat = new Beat(beat);
                var noteEndBeat = noteBeat + new Beat((int[])track.HoldBeat!);
                maximumEndBeat = Math.Max(maximumEndBeat, (double)noteEndBeat);
                generatedCount++;
                sampleIndex++;
                beat = startBeat + sampleIndex * step;
            }
        }

        return maximumEndBeat;
    }

    private static (Ir.Note FromNote, Ir.Note ToNote) GetTrackEndpoints(
        Ir.JudgeLine line,
        Ir.CurveNoteTrack track
    )
    {
        if (track.From < 0 || track.From >= line.NoteList.Count)
            throw new FormatException(
                string.Format(
                    ToolResources.curve_note_track_index_invalid,
                    ToolResources.curve_note_track_from,
                    track.From
                )
            );
        if (track.To < 0 || track.To >= line.NoteList.Count)
            throw new FormatException(
                string.Format(
                    ToolResources.curve_note_track_index_invalid,
                    ToolResources.curve_note_track_to,
                    track.To
                )
            );

        var fromNote =
            line.NoteList[track.From]
            ?? throw new FormatException(
                string.Format(
                    ToolResources.curve_note_track_null_endpoint,
                    ToolResources.curve_note_track_from
                )
            );
        var toNote =
            line.NoteList[track.To]
            ?? throw new FormatException(
                string.Format(
                    ToolResources.curve_note_track_null_endpoint,
                    ToolResources.curve_note_track_to
                )
            );
        return (fromNote, toNote);
    }

    private static List<Ir.Note> ExpandTrack(
        Ir.CurveNoteTrack track,
        Ir.Note fromNote,
        Ir.Note toNote,
        CancellationToken ct
    )
    {
        var density = ValidateTrack(track);
        var noteType = track.NoteType;

        var startBeat = (double)fromNote.StartBeat;
        var endBeat = (double)toNote.StartBeat;
        var totalBeats = endBeat - startBeat;
        var notes = new List<Ir.Note>();
        if (totalBeats <= 0)
            return notes;

        var step = 1d / density;
        var sampleIndex = 1;
        var beat = startBeat + step;
        while (beat < endBeat)
        {
            ct.ThrowIfCancellationRequested();
            if (notes.Count >= MaximumExpandedNotes)
                throw new FormatException(
                    string.Format(
                        ToolResources.curve_note_track_expansion_limit,
                        MaximumExpandedNotes
                    )
                );

            var progress = (beat - startBeat) / totalBeats;
            var easedProgress = ApplyCurve(progress, track.Curve);
            var noteBeat = new Beat(beat);
            var note = new Ir.Note
            {
                Above = fromNote.Above,
                StartBeat = noteBeat,
                EndBeat = new Beat((int[])noteBeat),
                PositionX =
                    fromNote.PositionX + (toNote.PositionX - fromNote.PositionX) * easedProgress,
                SpeedMultiplier = fromNote.SpeedMultiplier,
                Type = noteType,
            };

            if (noteType == NoteType.Hold)
                note.EndBeat = noteBeat + new Beat((int[])track.HoldBeat!);

            notes.Add(note);
            sampleIndex++;
            beat = startBeat + sampleIndex * step;
        }

        return notes;
    }

    private static uint ValidateTrack(Ir.CurveNoteTrack track)
    {
        if (!Enum.IsDefined(typeof(NoteType), track.NoteType))
            throw new FormatException(
                string.Format(ToolResources.curve_note_track_type_invalid, track.NoteType)
            );
        ArgumentNullException.ThrowIfNull(track.Curve);

        var density = track.Density == 0 ? 16 : track.Density;
        if (density > MaximumCurveDensity)
            throw new FormatException(
                string.Format(
                    ToolResources.curve_note_track_density_limit,
                    density,
                    MaximumCurveDensity
                )
            );

        if (
            track.NoteType == NoteType.Hold
            && (track.HoldBeat is null || track.HoldBeat <= new Beat(0))
        )
            throw new FormatException(ToolResources.curve_note_track_hold_beat_invalid);
        return density;
    }

    private static double ApplyCurve(double progress, Ir.CurveNoteEasing curve)
    {
        return curve.Type switch
        {
            Ir.CurveNoteEasingType.Standard => ApplyStandardEasing(progress, curve.EasingNumber),
            Ir.CurveNoteEasingType.Custom => Bezier.Evaluate(
                [curve.X1, curve.Y1, curve.X2, curve.Y2],
                progress
            ),
            Ir.CurveNoteEasingType.Steps => curve.Count > 0
                ? Math.Round(progress * curve.Count) / curve.Count
                : progress,
            Ir.CurveNoteEasingType.Elastic => ApplyElastic(progress, curve.Omega),
            _ => throw new FormatException(
                string.Format(ToolResources.curve_note_easing_type_invalid, curve.Type)
            ),
        };
    }

    private static double ApplyStandardEasing(double progress, int easingNumber)
    {
        if (easingNumber is < 1 or > 31)
            throw new FormatException(
                string.Format(ToolResources.curve_note_easing_number_invalid, easingNumber)
            );
        return new Ir.Easing(easingNumber).Interpolate(0f, 1f, 0d, 1d, progress);
    }

    private static double ApplyElastic(double progress, float omega)
    {
        if (Math.Abs(omega) <= Constants.FloatEpsilon)
            return progress;
        var angularFrequency = (double)omega;
        return 1d
            - Math.Pow(1d - progress, 2)
                * (
                    2d * Math.Sin(angularFrequency * progress) / angularFrequency
                    + Math.Cos(angularFrequency * progress)
                );
    }
}
