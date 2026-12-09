using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Common;
using IrEventLayer = KaedePhi.Core.Intermediate.Model.Events.EventLayer;
using IrIntEvent = KaedePhi.Core.Intermediate.Model.Events.Event<int>;
using IrSpeedEvent = KaedePhi.Core.Intermediate.Model.Events.Event<float>;
using PhigrosJudgeLine = KaedePhi.Core.Formats.Phigros.v3.Model.JudgeLine;
using PhigrosNote = KaedePhi.Core.Formats.Phigros.v3.Model.Note;
using PhigrosNoteType = KaedePhi.Core.Formats.Phigros.v3.Model.NoteType;
using PhigrosSpeedEvent = KaedePhi.Core.Formats.Phigros.v3.Model.SpeedEvent;

namespace KaedePhi.Tool.Converter.Phigros.v3.Utils;

/// <summary>
/// PhigrosV3 判定线到 IR 判定线的构建器。
/// </summary>
public static class IrJudgeLineBuilder
{
    /// <summary>
    /// 将源数据转换为目标格式的数据。
    /// </summary>
    /// <param name="src">源对象</param>
    /// <param name="index">分量索引</param>
    /// <param name="defaultBpm">谱面默认节拍速度。</param>
    /// <returns>转换或构建得到的结果。</returns>
    public static Ir.JudgeLine ConvertJudgeLine(PhigrosJudgeLine src, int index, float defaultBpm)
    {
        var horizonBeat = EventBuilder.GetJudgeLineHorizonBeat(src);
        var eventLayer = EventLayerBuilder.ConvertEventLayer(src, horizonBeat);

        return CreateIrJudgeLine(
            src,
            index,
            defaultBpm,
            NoteBuilder.ConvertNotes(src.NotesAbove, src.NotesBelow),
            eventLayer
        );
    }

    internal static List<Ir.JudgeLine> ConvertJudgeLines(
        PhigrosJudgeLine src,
        int index,
        float defaultBpm,
        Action<string>? warnLogger,
        CancellationToken ct
    )
    {
        var horizonBeat = EventBuilder.GetJudgeLineHorizonBeat(src);
        var eventLayer = EventLayerBuilder.ConvertEventLayer(src, horizonBeat);
        var speedEvents = src.SpeedEvents?.OrderBy(speedEvent => speedEvent.StartTime).ToList();
        var convertedNotes = new List<(int Index, PhigrosNote Source, Ir.Note Converted)>(
            src.NotesAbove.Count + src.NotesBelow.Count
        );

        var sourceNoteIndex = 0;
        foreach (var note in src.NotesAbove)
        {
            ct.ThrowIfCancellationRequested();
            convertedNotes.Add((sourceNoteIndex++, note, NoteBuilder.ConvertNote(note, true)));
        }

        foreach (var note in src.NotesBelow)
        {
            ct.ThrowIfCancellationRequested();
            convertedNotes.Add((sourceNoteIndex++, note, NoteBuilder.ConvertNote(note, false)));
        }

        var holdOverrides = new List<(int Index, PhigrosNote Source, Ir.Note Converted)>();
        var holdOverrideIndices = new HashSet<int>();
        foreach (var note in convertedNotes)
        {
            ct.ThrowIfCancellationRequested();
            if (
                note.Source.Type != PhigrosNoteType.Hold
                || !NeedsHoldSpeedOverride(note.Source, speedEvents)
            )
                continue;

            holdOverrides.Add((note.Index, note.Source, note.Converted));
            holdOverrideIndices.Add(note.Index);
        }

        var line = CreateIrJudgeLine(
            src,
            index,
            defaultBpm,
            convertedNotes
                .Where(note => !holdOverrideIndices.Contains(note.Index))
                .Select(note => note.Converted)
                .ToList(),
            eventLayer
        );
        var result = new List<Ir.JudgeLine> { line };

        foreach (var hold in holdOverrides)
        {
            ct.ThrowIfCancellationRequested();
            var clone = line.Clone();
            clone.Name = $"{line.Name}_Hold_{hold.Index + 1}";
            clone.NoteList = [hold.Converted.Clone()];

            var clonedLayer = clone.EventLayers.Single();
            var speedValue = (float)(hold.Source.Speed * Constants.SpeedValueRatio);
            clonedLayer.SpeedEvents = ReplaceSpeedEventsDuringHold(
                clonedLayer.SpeedEvents,
                hold.Converted.StartBeat,
                hold.Converted.EndBeat,
                speedValue
            );
            clonedLayer.AlphaEvents =
            [
                new IrIntEvent
                {
                    StartBeat = new Beat(Math.Min(0d, (double)hold.Converted.StartBeat)),
                    EndBeat = new Beat(
                        Math.Max(horizonBeat, (double)hold.Converted.EndBeat)
                    ),
                    StartValue = 0,
                    EndValue = 0,
                },
            ];

            warnLogger?.Invoke(
                $"PhigrosV3：判定线[{index}]“{line.Name}”的Hold音符#{hold.Index + 1}持续期间，speedEvent速度与Hold尾速度（{hold.Source.Speed}）不一致，已分离到透明克隆线并固定为Hold尾速度。"
            );
            result.Add(clone);
        }

        return result;
    }

    private static List<IrSpeedEvent> ReplaceSpeedEventsDuringHold(
        List<IrSpeedEvent>? sourceEvents,
        Beat holdStartBeat,
        Beat holdEndBeat,
        float holdSpeedValue
    )
    {
        var result = new List<IrSpeedEvent>();
        foreach (var sourceEvent in sourceEvents ?? [])
        {
            if (sourceEvent.EndBeat <= holdStartBeat || sourceEvent.StartBeat >= holdEndBeat)
            {
                result.Add(sourceEvent.Clone());
                continue;
            }

            if (sourceEvent.StartBeat < holdStartBeat && sourceEvent.EndBeat > holdStartBeat)
            {
                var beforeHold = sourceEvent.Clone();
                beforeHold.EndValue = sourceEvent.GetValueAtBeat(holdStartBeat);
                beforeHold.EndBeat = holdStartBeat;
                if (beforeHold.EndBeat > beforeHold.StartBeat)
                    result.Add(beforeHold);
            }

            if (sourceEvent.StartBeat < holdEndBeat && sourceEvent.EndBeat > holdEndBeat)
            {
                var afterHold = sourceEvent.Clone();
                afterHold.StartValue = sourceEvent.GetValueAtBeat(holdEndBeat);
                afterHold.StartBeat = holdEndBeat;
                if (afterHold.EndBeat > afterHold.StartBeat)
                    result.Add(afterHold);
            }
        }

        result.Add(
            new IrSpeedEvent
            {
                StartBeat = holdStartBeat,
                EndBeat = holdEndBeat,
                StartValue = holdSpeedValue,
                EndValue = holdSpeedValue,
            }
        );
        return result.OrderBy(speedEvent => speedEvent.StartBeat).ToList();
    }

    private static Ir.JudgeLine CreateIrJudgeLine(
        PhigrosJudgeLine src,
        int index,
        float defaultBpm,
        List<Ir.Note> notes,
        IrEventLayer eventLayer
    ) =>
        new()
        {
            Name = $"PhigrosLine_{index}",
            NoteList = notes,
            EventLayers = [eventLayer],
            BpmFactor = defaultBpm / src.Bpm,
        };

    private static bool NeedsHoldSpeedOverride(
        PhigrosNote hold,
        List<PhigrosSpeedEvent>? speedEvents
    )
    {
        var holdStartTime = (float)hold.Time;
        var holdEndTime = holdStartTime + hold.HoldTime;
        var speedAtHoldStart = 1f;

        if (speedEvents is not { Count: > 0 })
            return HasDifferentSpeed(speedAtHoldStart, hold.Speed);

        foreach (var speedEvent in speedEvents)
        {
            if (speedEvent.StartTime > holdStartTime)
            {
                if (
                    speedEvent.StartTime < holdEndTime
                    && HasDifferentSpeed(speedEvent.Value, hold.Speed)
                )
                    return true;

                if (speedEvent.StartTime >= holdEndTime)
                    break;
            }
            else
                speedAtHoldStart = speedEvent.Value;
        }

        return HasDifferentSpeed(speedAtHoldStart, hold.Speed);
    }

    private static bool HasDifferentSpeed(float speed, float holdSpeed) =>
        Math.Abs(speed - holdSpeed) > Constants.FloatEpsilon;
}
