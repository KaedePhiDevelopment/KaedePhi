using KaedePhi.Core.Primitives;
using KaedePhi.Tool.Converter.PhiChain;
using KaedePhi.Tool.Converter.PhiChain.Model;
using KaedePhi.Tool.Converter.PhiEdit;
using KaedePhi.Tool.Converter.PhiEdit.Model;
using KaedePhi.Tool.Converter.PhiFans;
using KaedePhi.Tool.Converter.PhiFans.Model;
using KaedePhi.Tool.Converter.Phigros.v3;
using KaedePhi.Tool.Converter.Phigros.v3.Model;
using KaedePhi.Tool.Converter.RePhiEdit;
using KaedePhi.Tool.Converter.RePhiEdit.Model;
using KaedePhi.Tool.Converter.StellateRePhiEditExtended;
using Ir = KaedePhi.Core.Intermediate.Model;
using Rpe = KaedePhi.Core.Formats.RePhiEdit.Model;

namespace KaedePhi.Tests.Converter;

public class JudgeLineGroupConversionTests
{
    [Fact]
    public void RePhiEditGroup_RoundTripsThroughIrAndClone()
    {
        var converter = new RePhiEditConverter();
        var source = new Rpe.Chart
        {
            BpmList = [new Rpe.BpmItem { Bpm = 120, StartBeat = new Beat([0, 0, 1]) }],
            JudgeLineList = [new Rpe.JudgeLine { Group = 3 }],
        };

        var intermediate = converter.ToIr(source, null);
        intermediate.JudgeLineList[0].Group.Should().Be(3);
        intermediate.JudgeLineList[0].Clone().Group.Should().Be(3);

        var converted = converter.FromIr(intermediate, new ConvertOption());

        converted.JudgeLineList[0].Group.Should().Be(3);
    }

    [Fact]
    public void StellateRePhiEditExtended_PreservesGroupsOnRegularLines()
    {
        var converter = new StellateRePhiEditExtendedConverter();
        var source = CreateIntermediateChart(group: 2);

        var converted = converter.FromIr(source, new ConvertOption());
        var roundTrip = converter.ToIr(converted, null);

        roundTrip.JudgeLineList[0].Group.Should().Be(2);
    }

    [Fact]
    public void UnsupportedExportFormats_WarnWhenDroppingNonDefaultGroup()
    {
        AssertGroupWarning(
            "PE",
            warnings =>
                new PhiEditConverter { OnWarning = warnings.Add }.FromIr(
                    CreateIntermediateChart(group: 4),
                    new IrToPhiEditConvertOptions()
                )
        );
        AssertGroupWarning(
            "PhiChain",
            warnings =>
                new PhiChainConverter { OnWarning = warnings.Add }.FromIr(
                    CreateIntermediateChart(group: 4),
                    new IrToPhiChainConvertOptions()
                )
        );
        AssertGroupWarning(
            "PhiFans",
            warnings =>
                new PhiFansConverter { OnWarning = warnings.Add }.FromIr(
                    CreateIntermediateChart(group: 4),
                    new IrToPhiFansConvertOptions()
                )
        );
        AssertGroupWarning(
            "PhigrosV3",
            warnings =>
                new PhigrosV3Converter { OnWarning = warnings.Add }.FromIr(
                    CreateIntermediateChart(group: 4),
                    new IrToPhigrosV3ConvertOptions()
                )
        );
    }

    private static void AssertGroupWarning(string target, Action<List<string>> convert)
    {
        var warnings = new List<string>();

        convert(warnings);

        warnings.Should().Contain(warning =>
            warning.Contains(target, StringComparison.Ordinal)
            && warning.Contains("JudgeLine.Group", StringComparison.Ordinal)
            && warning.Contains("4", StringComparison.Ordinal)
        );
    }

    private static Ir.Chart CreateIntermediateChart(int group) =>
        new()
        {
            BpmList = [new Ir.BpmItem { Bpm = 120, StartBeat = new Beat([0, 0, 1]) }],
            JudgeLineList = [new Ir.JudgeLine { Group = group }],
        };
}
