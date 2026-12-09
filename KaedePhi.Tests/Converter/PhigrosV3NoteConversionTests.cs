using KaedePhi.Core.Formats.Phigros.v3.Model;
using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Converter.Phigros.v3;
using PhigrosChart = KaedePhi.Core.Formats.Phigros.v3.Model.Chart;
using PhigrosEvent = KaedePhi.Core.Formats.Phigros.v3.Model.Event;
using PhigrosJudgeLine = KaedePhi.Core.Formats.Phigros.v3.Model.JudgeLine;
using PhigrosNote = KaedePhi.Core.Formats.Phigros.v3.Model.Note;
using PhigrosNoteType = KaedePhi.Core.Formats.Phigros.v3.Model.NoteType;
using IrNoteType = KaedePhi.Core.Primitives.NoteType;

namespace KaedePhi.Tests.Converter;

public class PhigrosV3NoteConversionTests
{
    [Fact]
    public void ToIr_HoldWithDifferentLineSpeedUsesTransparentHoldClone()
    {
        var sourceLine = new PhigrosJudgeLine
        {
            Bpm = 120f,
            NotesAbove =
            [
                new PhigrosNote
                {
                    Type = PhigrosNoteType.Hold,
                    Time = 64,
                    HoldTime = 64f,
                    Speed = 2f,
                },
                new PhigrosNote
                {
                    Type = PhigrosNoteType.Tap,
                    Time = 192,
                    Speed = 1f,
                },
            ],
            SpeedEvents =
            [
                new SpeedEvent(48f, 80f, 1.5f),
                new SpeedEvent(80f, 112f, 1f),
                new SpeedEvent(112f, 144f, 3f),
                new SpeedEvent(144f, 176f, 1.25f),
            ],
            JudgeLineDisappearEvents =
            [
                new PhigrosEvent
                {
                    StartTime = 0f,
                    EndTime = 256f,
                    Start = 1f,
                    End = 1f,
                },
            ],
        };
        var warnings = new List<string>();
        var converter = new PhigrosV3Converter { OnWarning = warnings.Add };

        var converted = converter.ToIr(new PhigrosChart { JudgeLineList = [sourceLine] }, null);

        converted.JudgeLineList.Should().HaveCount(2);
        var originalLine = converted.JudgeLineList[0];
        originalLine.NoteList.Should().ContainSingle();
        originalLine.NoteList[0].Type.Should().Be(IrNoteType.Tap);
        originalLine.EventLayers.Single().SpeedEvents.Should().NotBeEmpty();

        var holdLine = converted.JudgeLineList[1];
        holdLine.NoteList.Should().ContainSingle();
        holdLine.NoteList[0].Type.Should().Be(IrNoteType.Hold);
        ((double)holdLine.NoteList[0].EndBeat).Should().Be(4d);
        var clonedSpeedEvents = holdLine.EventLayers.Single().SpeedEvents!;
        clonedSpeedEvents.Should().HaveCount(5);
        clonedSpeedEvents
            .Select(speedEvent =>
                (
                    (double)speedEvent.StartBeat,
                    (double)speedEvent.EndBeat,
                    speedEvent.StartValue,
                    speedEvent.EndValue
                )
            )
            .Should()
            .Equal(
                (1.5d, 2d, 6.75f, 6.75f),
                (2d, 4d, 9f, 9f),
                (4d, 4.5d, 13.5f, 13.5f),
                (4.5d, 5.5d, 5.625f, 5.625f),
                (5.5d, 6.015625d, 5.625f, 5.625f)
            );

        var alphaEvent = holdLine.EventLayers.Single().AlphaEvents.Should().ContainSingle().Subject;
        alphaEvent.StartValue.Should().Be(0);
        alphaEvent.EndValue.Should().Be(0);
        warnings.Should().ContainSingle(message =>
            message.Contains("Hold尾速度", StringComparison.Ordinal)
            && message.Contains("透明克隆线", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void ToIr_HoldMatchingLineSpeedDoesNotCreateClone()
    {
        var sourceLine = new PhigrosJudgeLine
        {
            Bpm = 120f,
            NotesAbove =
            [
                new PhigrosNote
                {
                    Type = PhigrosNoteType.Hold,
                    Time = 96,
                    HoldTime = 64f,
                    Speed = 2f,
                },
            ],
            SpeedEvents = [new SpeedEvent(0f, 32f, 2f)],
        };
        var warnings = new List<string>();
        var converter = new PhigrosV3Converter { OnWarning = warnings.Add };

        var converted = converter.ToIr(new PhigrosChart { JudgeLineList = [sourceLine] }, null);

        converted.JudgeLineList.Should().ContainSingle();
        converted.JudgeLineList[0].NoteList.Should().ContainSingle();
        converted.JudgeLineList[0].NoteList[0].Type.Should().Be(IrNoteType.Hold);
        warnings.Should().BeEmpty();
    }

    [Fact]
    public void ToIr_HoldSpeedDifferentFromDefaultIsRepresentedWithoutLineSpeedEvents()
    {
        var sourceLine = new PhigrosJudgeLine
        {
            Bpm = 120f,
            NotesAbove =
            [
                new PhigrosNote
                {
                    Type = PhigrosNoteType.Hold,
                    Time = 0,
                    HoldTime = 64f,
                    Speed = 2f,
                },
            ],
        };
        var converter = new PhigrosV3Converter();

        var converted = converter.ToIr(new PhigrosChart { JudgeLineList = [sourceLine] }, null);

        converted.JudgeLineList.Should().HaveCount(2);
        converted.JudgeLineList[0].NoteList.Should().BeEmpty();
        var holdLine = converted.JudgeLineList[1];
        holdLine.NoteList.Should().ContainSingle();
        holdLine.EventLayers.Single().SpeedEvents.Should().ContainSingle(speedEvent =>
            speedEvent.StartValue == 9f && speedEvent.EndValue == 9f
        );
    }

    [Fact]
    public void ToIr_HoldOverrideSplitsSpeedEventCrossingBothHoldBoundaries()
    {
        var sourceLine = new PhigrosJudgeLine
        {
            Bpm = 120f,
            NotesAbove =
            [
                new PhigrosNote
                {
                    Type = PhigrosNoteType.Hold,
                    Time = 64,
                    HoldTime = 16f,
                    Speed = 2f,
                },
            ],
            SpeedEvents = [new SpeedEvent(56f, 88f, 1.5f)],
        };

        var converted = new PhigrosV3Converter().ToIr(
            new PhigrosChart { JudgeLineList = [sourceLine] },
            null
        );

        var cloneSpeedEvents = converted.JudgeLineList[1]
            .EventLayers.Single()
            .SpeedEvents!;
        cloneSpeedEvents
            .Select(speedEvent =>
                (
                    (double)speedEvent.StartBeat,
                    (double)speedEvent.EndBeat,
                    speedEvent.StartValue,
                    speedEvent.EndValue
                )
            )
            .Should()
            .Equal(
                (1.75d, 2d, 6.75f, 6.75f),
                (2d, 2.5d, 9f, 9f),
                (2.5d, 2.75d, 6.75f, 6.75f),
                (2.75d, 2.765625d, 6.75f, 6.75f)
            );
    }
}
