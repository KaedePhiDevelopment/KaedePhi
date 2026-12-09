using KaedePhi.Core.Intermediate.Model;
using KaedePhi.Core.Intermediate.Model.Controls;
using KaedePhi.Core.Intermediate.Model.Events;
using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Converter.Phigros.v3.Model;
using KaedePhi.Tool.Converter.Phigros.v3.Utils;
using IrEvents = KaedePhi.Core.Intermediate.Model.Events;

namespace KaedePhi.Tests.Converter;

public class PhigrosV3JudgeLineBuilderTests
{
    [Fact]
    public void RotateWithFather_WithoutFather_DoesNotWarn()
    {
        var line = new JudgeLine { Name = "Untitled", RotateWithFather = true };
        var warnings = new List<string>();

        var converted = new PhigrosV3JudgeLineBuilder(
            new IrToPhigrosV3ConvertOptions(),
            120f,
            64f,
            warnings.Add
        ).ConvertJudgeLine(line, [line]);

        converted.Should().NotBeNull();
        warnings.Should().BeEmpty();
        line.Father.Should().Be(-1);
        line.RotateWithFather.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FatherLine_AutomaticallyUnbindsWithoutWarning(
        bool classicMode,
        bool rotateWithFather
    )
    {
        var father = new JudgeLine
        {
            Name = "Untitled",
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(0, 1, 0.2d, 0.2d)],
                    MoveYEvents = [DoubleEvent(0, 1, 0.1d, 0.1d)],
                    RotateEvents = [DoubleEvent(0, 1, 30d, 30d)],
                },
            ],
        };
        var line = new JudgeLine
        {
            Name = "Untitled",
            Father = 0,
            RotateWithFather = rotateWithFather,
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(0, 1, 0d, 0d)],
                    MoveYEvents = [DoubleEvent(0, 1, 0d, 0d)],
                    RotateEvents = [DoubleEvent(0, 1, 10d, 10d)],
                },
            ],
        };
        var expectedLine = new JudgeLine
        {
            Name = "Untitled",
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(0, 1, 0.2d, 0.2d)],
                    MoveYEvents = [DoubleEvent(0, 1, 0.1d, 0.1d)],
                    RotateEvents =
                    [
                        DoubleEvent(
                            0,
                            1,
                            rotateWithFather ? 40d : 10d,
                            rotateWithFather ? 40d : 10d
                        ),
                    ],
                },
            ],
        };
        var originalLine = line.Clone();
        var originalFather = father.Clone();
        var options = new IrToPhigrosV3ConvertOptions();
        options.FatherLineUnbind.ClassicMode = classicMode;
        options.FatherLineUnbind.Precision = 4d;
        var warnings = new List<string>();
        var builder = new PhigrosV3JudgeLineBuilder(options, 120f, 64f, warnings.Add);

        var converted = builder.ConvertJudgeLine(line, [father, line]);
        var expected = builder.ConvertJudgeLine(expectedLine, [expectedLine]);

        converted.Should().NotBeNull();
        expected.Should().NotBeNull();
        converted!.JudgeLineMoveEvents[0].Start.Should().Be(expected!.JudgeLineMoveEvents[0].Start);
        converted.JudgeLineMoveEvents[0].Start2.Should().Be(expected.JudgeLineMoveEvents[0].Start2);
        converted
            .JudgeLineRotateEvents[0]
            .Start.Should()
            .Be(expected.JudgeLineRotateEvents[0].Start);
        warnings.Should().BeEmpty();
        line.Should().BeEquivalentTo(originalLine);
        father.Should().BeEquivalentTo(originalFather);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultControls_DoNotWarnWhenRepresentationDiffers(bool changeRepresentation)
    {
        var line = new JudgeLine { Name = "Untitled" };
        if (changeRepresentation)
        {
            line.PositionControls.Reverse();
            line.AlphaControls.Reverse();
            line.SizeControls.Reverse();
            line.SkewControls.Reverse();
            line.YControls.Reverse();
            List<ControlBase> controls =
            [
                .. line.PositionControls,
                .. line.AlphaControls,
                .. line.SizeControls,
                .. line.SkewControls,
                .. line.YControls,
            ];
            foreach (var control in controls)
            {
                control.X += 10f;
                control.Easing = new Easing(3);
            }
        }
        var originalLine = line.Clone();
        var warnings = new List<string>();

        var converted = new PhigrosV3JudgeLineBuilder(
            new IrToPhigrosV3ConvertOptions(),
            120f,
            64f,
            warnings.Add
        ).ConvertJudgeLine(line, [line]);

        converted.Should().NotBeNull();
        warnings.Should().BeEmpty();
        line.Should().BeEquivalentTo(originalLine);
    }

    [Fact]
    public void RePhiEdit_DefaultControlsAndInactiveFatherRotation_DoNotWarn()
    {
        var source = new KaedePhi.Core.Formats.RePhiEdit.Model.JudgeLine
        {
            Name = "Untitled",
            RotateWithFather = true,
        };
        source.PositionControls.Reverse();
        source.AlphaControls.Reverse();
        source.SizeControls.Reverse();
        source.SkewControls.Reverse();
        source.YControls.Reverse();
        var line = KaedePhi.Tool.Converter.RePhiEdit.Utils.JudgeLineBuilder.ConvertJudgeLine(
            source
        );
        var warnings = new List<string>();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter
        {
            OnWarning = warnings.Add,
        };

        var converted = converter.FromIr(CreateChart(line), new IrToPhigrosV3ConvertOptions());

        converted.JudgeLineList.Should().ContainSingle();
        warnings.Should().BeEmpty();
    }

    [Fact]
    public void NonDefaultControls_StillWarnForEachControlType()
    {
        var line = new JudgeLine { Name = "Untitled" };
        line.PositionControls[1].Pos = 2f;
        line.AlphaControls[1].Alpha = 0.5f;
        line.SizeControls[1].Size = 2f;
        line.SkewControls[1].Skew = 1f;
        line.YControls[1].Y = 2f;
        var warnings = new List<string>();

        var converted = new PhigrosV3JudgeLineBuilder(
            new IrToPhigrosV3ConvertOptions(),
            120f,
            64f,
            warnings.Add
        ).ConvertJudgeLine(line, [line]);

        converted.Should().NotBeNull();
        warnings
            .Should()
            .BeEquivalentTo(
                "PhigrosV3 不支持 JudgeLine.PositionControls（包含非默认数据）",
                "PhigrosV3 不支持 JudgeLine.AlphaControls（包含非默认数据）",
                "PhigrosV3 不支持 JudgeLine.SizeControls（包含非默认数据）",
                "PhigrosV3 不支持 JudgeLine.SkewControls（包含非默认数据）",
                "PhigrosV3 不支持 JudgeLine.YControls（包含非默认数据）"
            );
    }

    [Fact]
    public void NegativeAlpha_UsesEventInterpolationForZeroCrossing()
    {
        var line = new JudgeLine
        {
            EventLayers =
            [
                new EventLayer
                {
                    AlphaEvents =
                    [
                        new IrEvents.Event<int>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = -100,
                            EndValue = 100,
                            Easing = new Easing(5),
                        },
                    ],
                },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.NegativeAlpha.Enabled = true;

        var converted = new PhigrosV3JudgeLineBuilder(
            options,
            120f,
            PhigrosTime(2),
            null
        ).ConvertJudgeLine(line, [line]);

        // 输入判定线不被原地修改
        line.EventLayers[0].MoveYEvents.Should().BeNull();
        converted.Should().NotBeNull();
        // 负不透明度段仍被抬高到屏幕外
        converted!.JudgeLineMoveEvents.Should().Contain(e => e.Start2 > 1f || e.End2 > 1f);
    }

    [Fact]
    public void NegativeAlpha_MovementGapKeepsOriginalYOffset()
    {
        var line = new JudgeLine
        {
            EventLayers =
            [
                new EventLayer
                {
                    MoveYEvents =
                    [
                        new IrEvents.Event<double>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = 0.2,
                            EndValue = 0.2,
                        },
                    ],
                    AlphaEvents =
                    [
                        new IrEvents.Event<int>
                        {
                            StartBeat = Beat(1),
                            EndBeat = Beat(2),
                            StartValue = -1,
                            EndValue = -1,
                        },
                    ],
                },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.NegativeAlpha.Enabled = true;

        var converted = new PhigrosV3JudgeLineBuilder(
            options,
            120f,
            PhigrosTime(4),
            null
        ).ConvertJudgeLine(line, [line]);

        // 输入判定线不被原地修改
        line.EventLayers[0].MoveYEvents.Should().ContainSingle();
        line.EventLayers[0].MoveYEvents![0].StartValue.Should().Be(0.2d);
        line.EventLayers[0].MoveYEvents![0].EndValue.Should().Be(0.2d);
        converted.Should().NotBeNull();
        // 负不透明度段仍被抬高到屏幕外
        converted!.JudgeLineMoveEvents.Should().Contain(e => e.Start2 > 1f || e.End2 > 1f);
    }

    [Fact]
    public void NoAlphaEvents_KeepsJudgeLineInvisible()
    {
        var line = new JudgeLine();

        var converted = new PhigrosV3JudgeLineBuilder(
            new IrToPhigrosV3ConvertOptions(),
            120f,
            97f,
            null
        ).ConvertJudgeLine(line, [line]);

        converted.Should().NotBeNull();
        converted!.JudgeLineDisappearEvents.Should().ContainSingle();
        var fallback = converted.JudgeLineDisappearEvents[0];
        fallback.StartTime.Should().Be(0f);
        fallback.EndTime.Should().Be(97f);
        fallback.Start.Should().Be(0f);
        fallback.End.Should().Be(0f);
    }

    [Fact]
    public void DelayedFirstAlpha_FillsInvisiblePrefix()
    {
        var line = new JudgeLine
        {
            EventLayers =
            [
                new EventLayer
                {
                    AlphaEvents =
                    [
                        new IrEvents.Event<int>
                        {
                            StartBeat = Beat(2),
                            EndBeat = Beat(3),
                            StartValue = 255,
                            EndValue = 255,
                        },
                    ],
                },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.Alpha.CutPrecision = 1d;

        var converted = new PhigrosV3JudgeLineBuilder(options, 120f, 97f, null).ConvertJudgeLine(
            line,
            [line]
        );

        converted.Should().NotBeNull();
        var prefix = converted!.JudgeLineDisappearEvents[0];
        prefix.StartTime.Should().Be(0f);
        prefix.EndTime.Should().Be(64f);
        prefix.Start.Should().Be(0f);
        prefix.End.Should().Be(0f);
        var sourceEvent = converted.JudgeLineDisappearEvents[1];
        sourceEvent.StartTime.Should().Be(64f);
        sourceEvent.EndTime.Should().Be(96f);
        sourceEvent.Start.Should().Be(1f);
        sourceEvent.End.Should().Be(1f);
    }

    [Fact]
    public void FromIr_NegativeAlphaTailUsesChartEndTime()
    {
        var negativeAlphaLine = new JudgeLine
        {
            EventLayers =
            [
                new EventLayer
                {
                    AlphaEvents =
                    [
                        new IrEvents.Event<int>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = -1,
                            EndValue = -1,
                        },
                    ],
                },
            ],
        };
        var chart = CreateChart(negativeAlphaLine, new JudgeLine());
        var options = new IrToPhigrosV3ConvertOptions();
        options.NegativeAlpha.Enabled = true;
        options.Cutting.MisalignedXyEventPrecision = 1d;
        options.Alpha.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter().FromIr(
            chart,
            options
        );

        var chartEndTime = converted.JudgeLineList[1].JudgeLineDisappearEvents.Single().EndTime;
        chartEndTime.Should().Be(33f);
        var elevatedEndTime = converted
            .JudgeLineList[0]
            .JudgeLineMoveEvents.Where(e => e.Start2 > 1f || e.End2 > 1f)
            .Max(e => e.EndTime);
        elevatedEndTime.Should().Be(chartEndTime);
    }

    [Fact]
    public void FromIr_NegativeAlphaTailIncludesGeneratedCurveHoldEnd()
    {
        var line = new JudgeLine
        {
            NoteList =
            [
                new Note { StartBeat = Beat(0), EndBeat = Beat(0) },
                new Note { StartBeat = Beat(1.5), EndBeat = Beat(1.5) },
            ],
            CurveNoteTracks =
            [
                new CurveNoteTrack
                {
                    From = 0,
                    To = 1,
                    NoteType = NoteType.Hold,
                    HoldBeat = Beat(4),
                    Density = 1,
                },
            ],
            EventLayers =
            [
                new EventLayer
                {
                    AlphaEvents =
                    [
                        new IrEvents.Event<int>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = -1,
                            EndValue = -1,
                        },
                    ],
                },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.NegativeAlpha.Enabled = true;
        options.Cutting.MisalignedXyEventPrecision = 1d;
        options.Alpha.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter().FromIr(
            CreateChart(line, new JudgeLine()),
            options
        );

        var chartEndTime = converted.JudgeLineList[1].JudgeLineDisappearEvents.Single().EndTime;
        chartEndTime.Should().Be(161f);
        converted.JudgeLineList[0].NotesAbove.Should().ContainSingle(note =>
            note.Type == KaedePhi.Core.Formats.Phigros.v3.Model.NoteType.Hold
            && note.Time == 32
            && note.HoldTime == 128f
        );
        var elevatedEndTime = converted
            .JudgeLineList[0]
            .JudgeLineMoveEvents.Where(e => e.Start2 > 1f || e.End2 > 1f)
            .Max(e => e.EndTime);
        elevatedEndTime.Should().Be(chartEndTime);
    }

    [Fact]
    public void FromIr_HoldUsesMergedMultiLayerSpeedTimeline()
    {
        var line = new JudgeLine
        {
            NoteList = [Hold(1, 5f)],
            EventLayers =
            [
                new EventLayer { SpeedEvents = [SpeedEvent(0, 2, 4.5f, 4.5f)] },
                new EventLayer { SpeedEvents = [SpeedEvent(0, 2, 4.5f, 4.5f)] },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.MultiLayerMerge.ClassicMode = true;
        options.MultiLayerMerge.Precision = 1d;
        options.Speed.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(CreateChart(line), options)
            .JudgeLineList.Single();

        converted.NotesAbove.Single().Speed.Should().Be(2f);
        converted.SpeedEvents[0].Value.Should().Be(2f);
    }

    [Fact]
    public void FromIr_ChangingFinalSpeedEmitsEndValueInTail()
    {
        var line = new JudgeLine
        {
            EventLayers = [new EventLayer { SpeedEvents = [SpeedEvent(0, 2, 4.5f, 13.5f)] }],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.Speed.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(CreateChart(line), options)
            .JudgeLineList.Single();

        converted
            .SpeedEvents.Should()
            .SatisfyRespectively(
                e =>
                    e.Should()
                        .BeEquivalentTo(
                            new
                            {
                                StartTime = 0f,
                                EndTime = 32f,
                                Value = 1f,
                            }
                        ),
                e =>
                    e.Should()
                        .BeEquivalentTo(
                            new
                            {
                                StartTime = 32f,
                                EndTime = 64f,
                                Value = 2f,
                            }
                        ),
                e =>
                    e.Should()
                        .BeEquivalentTo(
                            new
                            {
                                StartTime = 64f,
                                EndTime = 1_000_000_000f,
                                Value = 3f,
                            }
                        )
            );
    }

    [Fact]
    public void FromIr_HoldSamplesSpeedPrefixGapBoundaryAndTail()
    {
        var line = new JudgeLine
        {
            NoteList = [Hold(0.5), Hold(2), Hold(3), Hold(4), Hold(6)],
            EventLayers =
            [
                new EventLayer
                {
                    SpeedEvents = [SpeedEvent(1, 2, 4.5f, 9f), SpeedEvent(4, 5, 13.5f, 13.5f)],
                },
            ],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.Speed.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(CreateChart(line), options)
            .JudgeLineList.Single();

        converted.NotesAbove.Select(n => n.Speed).Should().Equal(1f, 2f, 2f, 3f, 3f);
        converted.SpeedEvents[0].StartTime.Should().Be(32f);
    }

    [Fact]
    public void FromIr_WithMultipleBpms_ReparameterizesNotesAndAllEventChannels()
    {
        var firstLine = new JudgeLine
        {
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Tap,
                    StartBeat = Beat(2),
                    EndBeat = Beat(2),
                },
                new Note
                {
                    Type = NoteType.Hold,
                    StartBeat = Beat(3),
                    EndBeat = Beat(5),
                },
            ],
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(3, 5, 0, 1)],
                    MoveYEvents = [DoubleEvent(3, 5, 0, 1)],
                    RotateEvents = [DoubleEvent(3, 5, 0, 100)],
                    AlphaEvents = [IntEvent(3, 5, 0, 255)],
                    SpeedEvents = [SpeedEvent(3, 5, 4.5f, 9f)],
                },
            ],
        };
        var secondLine = new JudgeLine
        {
            BpmFactor = 2f,
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Tap,
                    StartBeat = Beat(2),
                    EndBeat = Beat(2),
                },
                new Note
                {
                    Type = NoteType.Hold,
                    StartBeat = Beat(3),
                    EndBeat = Beat(5),
                },
            ],
        };
        var chart = new Chart
        {
            BpmList =
            [
                new BpmItem { StartBeat = Beat(3.5), Bpm = 180f },
                new BpmItem { StartBeat = Beat(2), Bpm = 120f },
                new BpmItem { StartBeat = Beat(3.5), Bpm = 240f },
            ],
            JudgeLineList = [firstLine, secondLine],
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.Cutting.EasingPrecision = 1d;
        options.Cutting.MisalignedXyEventPrecision = 1d;
        options.Alpha.CutPrecision = 1d;
        options.Speed.CutPrecision = 1d;

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter().FromIr(
            chart,
            options
        );

        converted.JudgeLineList.Select(line => line.Bpm).Should().Equal(1000f, 1000f);

        var first = converted.JudgeLineList[0];
        first.NotesAbove[0].Time.Should().Be(533);
        first.NotesAbove[1].Time.Should().Be(800);
        first.NotesAbove[1].HoldTime.Should().Be(333f);
        AssertTimeError(first.NotesAbove[0].Time, 1d);
        AssertTimeError(first.NotesAbove[1].Time, 1.5d);
        AssertTimeError(first.NotesAbove[1].Time + first.NotesAbove[1].HoldTime, 2.125d);

        var second = converted.JudgeLineList[1];
        second.NotesAbove[0].Time.Should().Be(1067);
        second.NotesAbove[1].Time.Should().Be(1600);
        second.NotesAbove[1].HoldTime.Should().Be(667f);
        AssertTimeError(second.NotesAbove[0].Time, 2d);
        AssertTimeError(second.NotesAbove[1].Time, 3d);
        AssertTimeError(second.NotesAbove[1].Time + second.NotesAbove[1].HoldTime, 4.25d);

        AssertSplitAtTempoBoundary(first.JudgeLineMoveEvents.Select(e => (e.StartTime, e.EndTime)));
        AssertSplitAtTempoBoundary(
            first.JudgeLineRotateEvents.Select(e => (e.StartTime, e.EndTime))
        );
        AssertSplitAtTempoBoundary(
            first.JudgeLineDisappearEvents.Select(e => (e.StartTime, e.EndTime))
        );
        AssertSplitAtTempoBoundary(first.SpeedEvents.Select(e => (e.StartTime, e.EndTime)));
        first
            .SpeedEvents.Should()
            .Contain(eventItem =>
                eventItem.StartTime == 933f
                && eventItem.EndTime == 1000f
                && eventItem.Value == 1.25f
            );

        chart.BpmList.Select(item => item.Bpm).Should().Equal(180f, 120f, 240f);
        firstLine.BpmFactor.Should().Be(1f);
        ((double)firstLine.EventLayers[0].RotateEvents![0].StartBeat).Should().Be(3d);
        ((double)firstLine.EventLayers[0].RotateEvents![0].EndBeat).Should().Be(5d);
    }

    [Fact]
    public void FromIr_WithFloorPosition_LogsLossAndKeepsPhigrosDefault()
    {
        var source = new JudgeLine
        {
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Tap,
                    StartBeat = Beat(1),
                    EndBeat = Beat(1),
                    FloorPosition = 1f,
                    EndFloorPosition = 2f,
                },
            ],
            EventLayers =
            [
                new EventLayer
                {
                    RotateEvents =
                    [
                        new IrEvents.Event<double>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = 0d,
                            EndValue = 1d,
                            FloorPosition = 3f,
                        },
                    ],
                },
            ],
        };
        var warnings = new List<string>();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter();
        converter.OnWarning = warnings.Add;

        var converted = converter.FromIr(
            new Chart
            {
                BpmList = [new BpmItem { StartBeat = Beat(0), Bpm = 120f }],
                JudgeLineList = [source],
            },
            new IrToPhigrosV3ConvertOptions()
        );

        warnings
            .Should()
            .Contain(message => message.Contains("Note.FloorPosition") && message.Contains("0"));
        warnings
            .Should()
            .Contain(message => message.Contains("Event.FloorPosition") && message.Contains("0"));
        converted.JudgeLineList.Single().NotesAbove.Single().FloorPosition.Should().Be(0f);
    }

    [Fact]
    public void FromIr_WithoutBpmList_ThrowsFormatException()
    {
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter();
        var chart = new Chart { JudgeLineList = [new JudgeLine()] };

        var act = () => converter.FromIr(chart, new IrToPhigrosV3ConvertOptions());

        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void FromIr_WithSingleBpm_ReparameterizesNotesOnReusableInvisibleClones()
    {
        var source = new JudgeLine
        {
            BpmFactor = 2f,
            NoteList =
            [
                new Note { StartBeat = Beat(0.5), EndBeat = Beat(0.5) },
                new Note
                {
                    Type = NoteType.Hold,
                    StartBeat = Beat(1d / 3),
                    EndBeat = Beat(2d / 3),
                },
                new Note { StartBeat = Beat(2d / 3), EndBeat = Beat(2d / 3) },
                new Note { StartBeat = Beat(1d / 5), EndBeat = Beat(1d / 5) },
            ],
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(0, 1, 0, 1)],
                    AlphaEvents = [IntEvent(0, 1, 255, 255)],
                    SpeedEvents = [SpeedEvent(0, 1, 4.5f, 4.5f)],
                },
            ],
        };
        var chart = CreateChart(source);
        var warnings = new List<string>();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter
        {
            OnWarning = warnings.Add,
        };

        var converted = converter.FromIr(chart, new IrToPhigrosV3ConvertOptions());

        converted.JudgeLineList.Should().HaveCount(3);
        var regularLine = converted.JudgeLineList[0];
        regularLine.Bpm.Should().Be(60f);
        regularLine.NotesAbove.Select(note => note.Time).Should().Equal(16);

        var tripletLine = converted.JudgeLineList[1];
        tripletLine.Bpm.Should().Be(180f);
        tripletLine.NotesAbove.Select(note => note.Time).Should().Equal(32, 64);
        tripletLine.NotesAbove[0].HoldTime.Should().Be(32f);
        tripletLine.JudgeLineMoveEvents[0].EndTime.Should().Be(1.5f);
        tripletLine.SpeedEvents[0].EndTime.Should().Be(1.5f);
        tripletLine.JudgeLineDisappearEvents.Should().ContainSingle();
        tripletLine.JudgeLineDisappearEvents[0].EndTime.Should().Be(1_000_000_000f);
        tripletLine.JudgeLineDisappearEvents[0].Start.Should().Be(0f);
        tripletLine.JudgeLineDisappearEvents[0].End.Should().Be(0f);

        warnings.Should().Contain(message =>
            message.Contains("对应的 32×拍数不是整数", StringComparison.Ordinal)
            && message.Contains("BPM=180", StringComparison.Ordinal)
            && message.Contains("时间倍率 k=3", StringComparison.Ordinal)
        );
        warnings.Should().Contain(message =>
            message.Contains("已移动到新建透明克隆线", StringComparison.Ordinal)
            && message.Contains("BPM=180", StringComparison.Ordinal)
        );
        warnings.Should().Contain(message =>
            message.Contains("已移动到复用透明克隆线", StringComparison.Ordinal)
            && message.Contains("BPM=180", StringComparison.Ordinal)
        );

        var quintupletLine = converted.JudgeLineList[2];
        quintupletLine.Bpm.Should().Be(300f);
        quintupletLine.NotesAbove.Select(note => note.Time).Should().Equal(32);
        quintupletLine.JudgeLineDisappearEvents.Should().ContainSingle();
        quintupletLine.JudgeLineDisappearEvents[0].Start.Should().Be(0f);
        quintupletLine.JudgeLineDisappearEvents[0].End.Should().Be(0f);
        source.NoteList.Should().HaveCount(4);
        source.EventLayers[0].AlphaEvents.Should().ContainSingle();
    }

    [Fact]
    public void FromIr_WithMultipleBpms_DoesNotCreateExactTimingClones()
    {
        var chart = new Chart
        {
            BpmList =
            [
                new BpmItem { StartBeat = Beat(0), Bpm = 120f },
                new BpmItem { StartBeat = Beat(4), Bpm = 180f },
            ],
            JudgeLineList =
            [
                new JudgeLine
                {
                    NoteList = [new Note { StartBeat = Beat(1d / 3), EndBeat = Beat(1d / 3) }],
                },
            ],
        };

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(chart, new IrToPhigrosV3ConvertOptions());

        converted.JudgeLineList.Should().ContainSingle();
        converted.JudgeLineList[0].Bpm.Should().Be(1000f);
        converted.JudgeLineList[0].NotesAbove.Single().Time.Should().Be(89);
    }

    [Fact]
    public void FromIr_WithSameTargetBpmOnDifferentLines_CreatesSeparateClones()
    {
        var firstLine = new JudgeLine
        {
            NoteList = [new Note { StartBeat = Beat(1d / 3), EndBeat = Beat(1d / 3) }],
        };
        var secondLine = new JudgeLine
        {
            NoteList = [new Note { StartBeat = Beat(2d / 3), EndBeat = Beat(2d / 3) }],
        };

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(CreateChart(firstLine, secondLine), new IrToPhigrosV3ConvertOptions());

        converted.JudgeLineList.Should().HaveCount(4);
        converted.JudgeLineList[1].Bpm.Should().Be(360f);
        converted.JudgeLineList[1].NotesAbove.Single().Time.Should().Be(32);
        converted.JudgeLineList[3].Bpm.Should().Be(360f);
        converted.JudgeLineList[3].NotesAbove.Single().Time.Should().Be(64);
    }

    [Fact]
    public void FromIr_WithSingleBpm_DoesNotApplyMappedTimeSentinel()
    {
        var chart = new Chart
        {
            BpmList = [new BpmItem { StartBeat = Beat(0), Bpm = 120f }],
            JudgeLineList =
            [
                new JudgeLine
                {
                    NoteList =
                    [
                        new Note { StartBeat = Beat(3_750_000), EndBeat = Beat(3_750_000) },
                    ],
                },
            ],
        };

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(chart, new IrToPhigrosV3ConvertOptions())
            .JudgeLineList.Single();

        converted.Bpm.Should().Be(120f);
        converted.NotesAbove.Single().Time.Should().Be(120_000_000);
    }

    [Theory]
    [InlineData(150f, 1f, 0d)]
    [InlineData(180f, 2f, 0d)]
    [InlineData(172.5f, 0.5f, 3.5d)]
    public void FromIr_WithSingleBpm_PreservesSourceBpmAndBeatTime(
        float sourceBpm,
        float bpmFactor,
        double bpmStartBeat
    )
    {
        var source = new JudgeLine
        {
            BpmFactor = bpmFactor,
            NoteList =
            [
                new Note { StartBeat = Beat(0.5), EndBeat = Beat(0.5) },
                new Note
                {
                    Type = NoteType.Hold,
                    StartBeat = Beat(1.25),
                    EndBeat = Beat(2.5),
                },
            ],
            EventLayers =
            [
                new EventLayer
                {
                    MoveXEvents = [DoubleEvent(0.5, 2.5, 0d, 1d)],
                    MoveYEvents = [DoubleEvent(0.5, 2.5, 0d, 1d)],
                    RotateEvents = [DoubleEvent(0.5, 2.5, 10d, 20d)],
                    AlphaEvents = [IntEvent(0.5, 2.5, 255, 255)],
                    SpeedEvents = [SpeedEvent(0.5, 2.5, 4.5f, 9f)],
                },
            ],
        };
        var chart = new Chart
        {
            BpmList = [new BpmItem { StartBeat = Beat(bpmStartBeat), Bpm = sourceBpm }],
            JudgeLineList = [source, new JudgeLine()],
        };
        var originalChart = chart.Clone();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter();

        var converted = converter.FromIr(chart, new IrToPhigrosV3ConvertOptions());
        var expected = converter.FromIr(
            new Chart
            {
                BpmList = [new BpmItem { StartBeat = Beat(0), Bpm = sourceBpm }],
                JudgeLineList = chart.JudgeLineList,
            },
            new IrToPhigrosV3ConvertOptions()
        );

        converted.JudgeLineList[0].Bpm.Should().Be(sourceBpm / bpmFactor);
        converted.JudgeLineList[1].Bpm.Should().Be(sourceBpm);
        converted.JudgeLineList[0].NotesAbove.Select(note => note.Time).Should().Equal(16, 40);
        converted.JudgeLineList[0].NotesAbove[1].HoldTime.Should().Be(40f);
        converted.JudgeLineList[1].JudgeLineDisappearEvents.Single().EndTime.Should().Be(81f);
        converted.Should().BeEquivalentTo(expected);
        chart.Should().BeEquivalentTo(originalChart);
    }

    [Fact]
    public void FromIr_WithMultipleBpms_DerivesHoldTimeFromQuantizedEndpoints()
    {
        var source = new JudgeLine
        {
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Hold,
                    StartBeat = Beat(1),
                    EndBeat = Beat(2),
                },
            ],
        };

        var converted = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter()
            .FromIr(
                new Chart
                {
                    BpmList =
                    [
                        new BpmItem { StartBeat = Beat(0), Bpm = 120f },
                        new BpmItem { StartBeat = Beat(3), Bpm = 240f },
                    ],
                    JudgeLineList = [source],
                },
                new IrToPhigrosV3ConvertOptions()
            )
            .JudgeLineList.Single()
            .NotesAbove.Single();

        converted.Time.Should().Be(267);
        converted.HoldTime.Should().Be(266f);
        AssertTimeError(converted.Time, 0.5d);
        AssertTimeError(converted.Time + converted.HoldTime, 1d);
    }

    [Fact]
    public void FromIr_WithSingleBpmAndAncestorFactorMismatch_AllowsParentUnbind()
    {
        var chart = new Chart
        {
            BpmList = [new BpmItem { StartBeat = Beat(0), Bpm = 120f }],
            JudgeLineList =
            [
                new JudgeLine(),
                new JudgeLine { Father = 0 },
                new JudgeLine
                {
                    Father = 1,
                    BpmFactor = 2f,
                    NoteList =
                    [
                        new Note
                        {
                            Type = NoteType.Tap,
                            StartBeat = Beat(1),
                            EndBeat = Beat(1),
                        },
                    ],
                },
            ],
        };

        Action act = () =>
            new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter().FromIr(
                chart,
                new IrToPhigrosV3ConvertOptions()
            );

        act.Should().NotThrow();
    }

    [Fact]
    public void FromIr_WithMultipleBpms_RejectsTimeAtTailEventSentinel()
    {
        var chart = new Chart
        {
            BpmList =
            [
                new BpmItem { StartBeat = Beat(0), Bpm = 120f },
                new BpmItem { StartBeat = Beat(1), Bpm = 240f },
            ],
            JudgeLineList =
            [
                new JudgeLine
                {
                    NoteList =
                    [
                        new Note
                        {
                            Type = NoteType.Tap,
                            StartBeat = Beat(7_499_999),
                            EndBeat = Beat(7_499_999),
                        },
                    ],
                },
            ],
        };

        Action act = () =>
            new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter().FromIr(
                chart,
                new IrToPhigrosV3ConvertOptions()
            );

        act.Should()
            .Throw<FormatException>()
            .WithMessage("*Phigros mapped time conflicts with the tail-event sentinel*");
    }

    [Fact]
    public void FromIr_WithFloorPositionOnFilteredLine_LogsDiscardBeforeFiltering()
    {
        var source = new JudgeLine
        {
            Texture = "filtered.png",
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Tap,
                    StartBeat = Beat(1),
                    EndBeat = Beat(1),
                    FloorPosition = 1f,
                },
            ],
        };
        var warnings = new List<string>();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter
        {
            OnWarning = warnings.Add,
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.LineFilter.RemoveTextureLine = true;

        var converted = converter.FromIr(CreateChart(source), options);

        converted.JudgeLineList.Should().BeEmpty();
        warnings
            .Should()
            .Contain(message => message.Contains("Note.FloorPosition") && message.Contains("丢弃"));
    }

    [Fact]
    public void FromIr_WithFloorPositionOnFilteredFather_LogsDiscardBeforeUnbinding()
    {
        var parent = new JudgeLine
        {
            Texture = "filtered.png",
            EventLayers =
            [
                new EventLayer
                {
                    RotateEvents =
                    [
                        new IrEvents.Event<double>
                        {
                            StartBeat = Beat(0),
                            EndBeat = Beat(1),
                            StartValue = 0d,
                            EndValue = 1d,
                            FloorPosition = 1f,
                        },
                    ],
                },
            ],
        };
        var child = new JudgeLine
        {
            Father = 0,
            NoteList =
            [
                new Note
                {
                    Type = NoteType.Tap,
                    StartBeat = Beat(1),
                    EndBeat = Beat(1),
                },
            ],
        };
        var warnings = new List<string>();
        var converter = new global::KaedePhi.Tool.Converter.Phigros.v3.PhigrosV3Converter
        {
            OnWarning = warnings.Add,
        };
        var options = new IrToPhigrosV3ConvertOptions();
        options.LineFilter.RemoveTextureLine = true;

        var converted = converter.FromIr(CreateChart(parent, child), options);

        converted.JudgeLineList.Should().ContainSingle();
        warnings
            .Should()
            .Contain(message =>
                message.Contains("Event.FloorPosition") && message.Contains("丢弃")
            );
    }

    [Fact]
    public void FatherLineLookup_UsesSourceObjectIdentity()
    {
        var father = new CollidingJudgeLine();
        var source = new CollidingJudgeLine
        {
            Father = 0,
            NoteList = [new Note { StartBeat = Beat(1), EndBeat = Beat(1) }],
        };
        var options = new IrToPhigrosV3ConvertOptions();

        var converted = new PhigrosV3JudgeLineBuilder(options, 120f, 2f, null).ConvertJudgeLine(
            source,
            [father, source]
        );

        converted.Should().NotBeNull();
        converted!.NotesAbove.Should().ContainSingle();
    }

    private static Beat Beat(double value) => new(value);

    private static Chart CreateChart(params JudgeLine[] lines) =>
        new()
        {
            BpmList = [new BpmItem { StartBeat = Beat(0), Bpm = 120f }],
            JudgeLineList = [.. lines],
        };

    private static Note Hold(double endBeat, float speedMultiplier = 1f) =>
        new()
        {
            Type = NoteType.Hold,
            StartBeat = Beat(0),
            EndBeat = Beat(endBeat),
            SpeedMultiplier = speedMultiplier,
        };

    private static IrEvents.Event<float> SpeedEvent(
        double startBeat,
        double endBeat,
        float startValue,
        float endValue
    ) =>
        new()
        {
            StartBeat = Beat(startBeat),
            EndBeat = Beat(endBeat),
            StartValue = startValue,
            EndValue = endValue,
        };

    private static IrEvents.Event<double> DoubleEvent(
        double startBeat,
        double endBeat,
        double startValue,
        double endValue
    ) =>
        new()
        {
            StartBeat = Beat(startBeat),
            EndBeat = Beat(endBeat),
            StartValue = startValue,
            EndValue = endValue,
        };

    private static IrEvents.Event<int> IntEvent(
        double startBeat,
        double endBeat,
        int startValue,
        int endValue
    ) =>
        new()
        {
            StartBeat = Beat(startBeat),
            EndBeat = Beat(endBeat),
            StartValue = startValue,
            EndValue = endValue,
        };

    private static void AssertSplitAtTempoBoundary(IEnumerable<(float Start, float End)> events)
    {
        events.Should().Contain((800f, 933f));
        events.Should().Contain((933f, 1000f));
        events.Should().Contain((1000f, 1133f));
    }

    private static void AssertTimeError(double time, double expectedSeconds) =>
        Math.Abs(time * 0.001875d - expectedSeconds).Should().BeLessThanOrEqualTo(0.001d);

    private static float PhigrosTime(double beat) => (float)(beat * 32d);

    private sealed class CollidingJudgeLine : JudgeLine
    {
        public override int GetHashCode() => 1;
    }
}
