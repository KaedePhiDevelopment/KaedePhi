using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Converter.PhiChain;
using KaedePhi.Tool.Converter.PhiChain.Model;
using PhiChainNoteBuilder = KaedePhi.Tool.Converter.PhiChain.Utils.NoteBuilder;
using KaedePhi.Tool.Converter.PhiEdit;
using KaedePhi.Tool.Converter.PhiEdit.Model;
using KaedePhi.Tool.Converter.PhiFans;
using KaedePhi.Tool.Converter.PhiFans.Model;
using KaedePhi.Tool.Converter.Phigros.v3;
using KaedePhi.Tool.Converter.Phigros.v3.Model;
using KaedePhi.Tool.Converter.RePhiEdit;
using KaedePhi.Tool.Converter.RePhiEdit.Model;
using Ir = KaedePhi.Core.Intermediate.Model;
using Pc = KaedePhi.Core.Formats.PhiChain.v6.Model;

namespace KaedePhi.Tests.Converter;

public class CurveNoteTrackConversionTests
{
    [Fact]
    public void JudgeLineClone_RemapCurveTrackIndexesAfterSkippingNullNotes()
    {
        var source = new Ir.JudgeLine
        {
            NoteList =
            [
                new Ir.Note(),
                null!,
                new Ir.Note(),
                new Ir.Note(),
            ],
            CurveNoteTracks = [new Ir.CurveNoteTrack { From = 2, To = 3 }],
        };

        var clone = source.Clone();
        var clonedTrack = clone.CurveNoteTracks.Should().ContainSingle().Subject;

        clone.NoteList.Should().HaveCount(3);
        clonedTrack.From.Should().Be(1);
        clonedTrack.To.Should().Be(2);
        source.CurveNoteTracks[0].From.Should().Be(2);
        source.CurveNoteTracks[0].To.Should().Be(3);
    }

    [Fact]
    public void JudgeLineClone_LeavesTrackEndpointInvalidWhenItReferencesDroppedNullNote()
    {
        var source = new Ir.JudgeLine
        {
            NoteList = [null!, new Ir.Note()],
            CurveNoteTracks = [new Ir.CurveNoteTrack { From = 0, To = 1 }],
        };

        var clone = source.Clone();
        var clonedTrack = clone.CurveNoteTracks.Should().ContainSingle().Subject;

        clone.NoteList.Should().ContainSingle();
        clonedTrack.From.Should().Be(-1);
        clonedTrack.To.Should().Be(0);
    }

    [Fact]
    public void PhiChainRoundTrip_PreservesCurveTrackAndAnchorNotes()
    {
        var source = new Pc.Chart
        {
            Lines =
            [
                new Pc.SerializedLine
                {
                    Notes =
                    [
                        new Pc.Note { Beat = new Beat(0), X = -1f },
                        new Pc.Note { Beat = new Beat(1), X = 1f },
                    ],
                    CurveNoteTracks =
                    [
                        new Pc.CurveNoteTrack
                        {
                            From = 0,
                            To = 1,
                            NoteType = Pc.NoteType.Hold,
                            HoldBeat = new Beat(1d / 4d),
                            Density = 8,
                            Curve = new Pc.Easing
                            {
                                EasingType = Pc.EasingKind.Custom,
                                X1 = 0.2f,
                                Y1 = 0.3f,
                                X2 = 0.8f,
                                Y2 = 0.9f,
                            },
                        },
                    ],
                },
            ],
        };

        var converter = new PhiChainConverter();
        var ir = converter.ToIr(source, new PhiChainToIrConvertOptions());
        var irLine = ir.JudgeLineList.Should().ContainSingle().Subject;

        irLine.NoteList.Should().HaveCount(2);
        var irTrack = irLine.CurveNoteTracks.Should().ContainSingle().Subject;
        irTrack.From.Should().Be(0);
        irTrack.To.Should().Be(1);
        irTrack.NoteType.Should().Be(NoteType.Hold);
        irTrack.HoldBeat.Should().Be(new Beat(1d / 4d));
        irTrack.Density.Should().Be(8);
        irTrack.Curve.Type.Should().Be(Ir.CurveNoteEasingType.Custom);
        irTrack.Curve.X1.Should().Be(0.2f);
        irTrack.Curve.Y1.Should().Be(0.3f);
        irTrack.Curve.X2.Should().Be(0.8f);
        irTrack.Curve.Y2.Should().Be(0.9f);

        var exported = converter.FromIr(ir, new IrToPhiChainConvertOptions());
        var exportedLine = exported.Lines.Should().ContainSingle().Subject;

        exportedLine.Notes.Should().HaveCount(2);
        var exportedTrack = exportedLine.CurveNoteTracks.Should().ContainSingle().Subject;
        exportedTrack.From.Should().Be(0);
        exportedTrack.To.Should().Be(1);
        exportedTrack.NoteType.Should().Be(Pc.NoteType.Hold);
        exportedTrack.HoldBeat.Should().Be(new Beat(1d / 4d));
        exportedTrack.Density.Should().Be(8);
        exportedTrack.Curve.EasingType.Should().Be(Pc.EasingKind.Custom);
        exportedTrack.Curve.X1.Should().Be(0.2f);
        exportedTrack.Curve.Y1.Should().Be(0.3f);
        exportedTrack.Curve.X2.Should().Be(0.8f);
        exportedTrack.Curve.Y2.Should().Be(0.9f);
    }

    [Theory]
    [InlineData(Pc.EasingKind.EaseInOutQuad, Ir.CurveNoteEasingType.Standard, 7)]
    [InlineData(Pc.EasingKind.Custom, Ir.CurveNoteEasingType.Custom, 1)]
    [InlineData(Pc.EasingKind.Steps, Ir.CurveNoteEasingType.Steps, 1)]
    [InlineData(Pc.EasingKind.Elastic, Ir.CurveNoteEasingType.Elastic, 1)]
    public void CurveEasingKinds_RoundTripWithoutLosingParameters(
        Pc.EasingKind sourceType,
        Ir.CurveNoteEasingType expectedType,
        int expectedEasingNumber
    )
    {
        var source = new Pc.CurveNoteTrack
        {
            Curve = new Pc.Easing
            {
                EasingType = sourceType,
                X1 = 0.1f,
                Y1 = 0.2f,
                X2 = 0.7f,
                Y2 = 0.8f,
                Count = 5,
                Omega = 6f,
            },
        };

        var ir = PhiChainNoteBuilder.ConvertCurveNoteTrack(source);
        var exported = PhiChainNoteBuilder.ConvertCurveNoteTrack(ir);

        ir.Curve.Type.Should().Be(expectedType);
        ir.Curve.EasingNumber.Should().Be(expectedEasingNumber);
        ir.Curve.X1.Should().Be(0.1f);
        ir.Curve.Y1.Should().Be(0.2f);
        ir.Curve.X2.Should().Be(0.7f);
        ir.Curve.Y2.Should().Be(0.8f);
        ir.Curve.Count.Should().Be(5);
        ir.Curve.Omega.Should().Be(6f);
        exported.Curve.EasingType.Should().Be(sourceType);
        exported.Curve.X1.Should().Be(0.1f);
        exported.Curve.Y1.Should().Be(0.2f);
        exported.Curve.X2.Should().Be(0.7f);
        exported.Curve.Y2.Should().Be(0.8f);
        exported.Curve.Count.Should().Be(5);
        exported.Curve.Omega.Should().Be(6f);
    }

    [Fact]
    public void UnsupportedExportFormats_ExpandTracksWithoutMutatingIr()
    {
        var chart = CreateChart(
            new Ir.CurveNoteTrack
            {
                From = 0,
                To = 1,
                NoteType = NoteType.Drag,
                Density = 2,
            }
        );

        var phiEdit = new PhiEditConverter().FromIr(chart, new IrToPhiEditConvertOptions());
        var rePhiEdit = new RePhiEditConverter().FromIr(chart, new ConvertOption());
        var phiFans = new PhiFansConverter().FromIr(chart, new IrToPhiFansConvertOptions());
        var phigros = new PhigrosV3Converter().FromIr(
            chart,
            new IrToPhigrosV3ConvertOptions()
        );

        phiEdit.JudgeLineList.Should().ContainSingle().Which.NoteList.Should().HaveCount(3);
        rePhiEdit.JudgeLineList.Should().ContainSingle().Which.Notes.Should().HaveCount(3);
        phiFans.JudgeLineList.Should().ContainSingle().Which.NoteList.Should().HaveCount(3);
        (
            phigros.JudgeLineList.Should().ContainSingle().Subject.NotesAbove.Count
            + phigros.JudgeLineList[0].NotesBelow.Count
        ).Should().Be(3);
        chart.JudgeLineList[0].NoteList.Should().HaveCount(2);
        chart.JudgeLineList[0].CurveNoteTracks.Should().ContainSingle();
    }

    private static Ir.Chart CreateChart(Ir.CurveNoteTrack track) =>
        new()
        {
            BpmList = [new Ir.BpmItem { Bpm = 120f, StartBeat = new Beat(0) }],
            JudgeLineList =
            [
                new Ir.JudgeLine
                {
                    NoteList =
                    [
                        new Ir.Note
                        {
                            StartBeat = new Beat(0),
                            EndBeat = new Beat(0),
                            PositionX = -1d,
                        },
                        new Ir.Note
                        {
                            StartBeat = new Beat(1),
                            EndBeat = new Beat(1),
                            PositionX = 1d,
                        },
                    ],
                    CurveNoteTracks = [track],
                    EventLayers = [new Ir.Events.EventLayer()],
                },
            ],
        };
}
