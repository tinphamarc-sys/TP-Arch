using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class DimStyleSpecTests
    {
        [Theory]
        [InlineData(100, "M-Dim_1.100")]
        [InlineData(50, "M-Dim_1.50")]
        [InlineData(12.5, "M-Dim_1.12.5")]
        [InlineData(0, "M-Dim_1.100")]
        public void NameFor_Uses_Scale_Denominator(double scale, string expected)
        {
            Assert.Equal(expected, new DimStyleSpec().NameFor(scale));
        }

        [Fact]
        public void NameFor_Pattern_Without_Placeholder_Appends_Scale()
        {
            Assert.Equal("DIM100", new DimStyleSpec { Name = "DIM" }.NameFor(100));
        }

        [Fact]
        public void NameFor_Empty_Pattern_Falls_Back_To_Default()
        {
            Assert.Equal("M-Dim_1.50", new DimStyleSpec { Name = " " }.NameFor(50));
        }

        [Theory]
        [InlineData("TPA_DIM_100", true)]
        [InlineData("TPA_TK_DIM_50", true)]
        [InlineData("tpa_dim_25", true)]
        [InlineData("TPA_TK_LEADER_50", false)]
        [InlineData("M-Dim_1.100", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsLegacyToolStyle_Only_Old_Dim_Styles(string? name, bool expected)
        {
            Assert.Equal(expected, DimStyleSpec.IsLegacyToolStyle(name));
        }

        [Fact]
        public void Defaults_Match_User_Sample_M_Dim_1_100()
        {
            var spec = new DimStyleSpec();

            Assert.Equal("Arial", spec.TextStyle);
            Assert.Equal(0.8, spec.TextWidth, 6);
            Assert.Equal(2.5, spec.TextHeight, 6);
            Assert.Equal("_ARCHTICK", spec.Arrow);
            Assert.Equal(0.9, spec.ArrowSize, 6);
            Assert.Equal(7, spec.BaselineSpacing, 6);
            Assert.Equal(7, spec.FixedExtension, 6);
            Assert.Equal(253, spec.LineColor);
            Assert.Equal(253, spec.ExtensionColor);
            Assert.Equal(2, spec.TextColor);
        }

        [Fact]
        public void Repo_Standards_Read_Dim_Style()
        {
            DimStyleSpec spec = TestStandards.Load().Dim.Style;

            Assert.Equal("M-Dim_1.100", spec.NameFor(100));
            Assert.Equal(2.5, spec.TextHeight, 6);
            Assert.Equal("_ARCHTICK", spec.Arrow);
            Assert.Equal(2, spec.TextColor);
        }

        [Fact]
        public void Old_Dim_Json_Without_Style_Gets_Defaults()
        {
            ProjectSettings settings = StandardsParser.Parse(name => name == StandardsParser.ProjectDefaultsFile
                ? "{\"drawingScale\":100,\"dim\":{\"spacingPaper\":7}}"
                : null);

            Assert.NotNull(settings.Dim.Style);
            Assert.Equal("M-Dim_1.100", settings.Dim.Style.NameFor(100));
        }

        [Fact]
        public void Partial_Style_Json_Keeps_Other_Defaults()
        {
            ProjectSettings settings = StandardsParser.Parse(name => name == StandardsParser.ProjectDefaultsFile
                ? "{\"dim\":{\"style\":{\"textHeight\":2}}}"
                : null);

            Assert.Equal(2, settings.Dim.Style.TextHeight, 6);
            Assert.Equal(0.9, settings.Dim.Style.ArrowSize, 6);
            Assert.Equal("Arial", settings.Dim.Style.TextStyle);
        }

        [Fact]
        public void Settings_Saved_Before_Style_Load_With_Defaults()
        {
            var old = new ProjectSettings();
            old.Dim.Style = null!;
            DataEnvelope saved = SettingsStorage.Serializer.Wrap(old);
            Assert.Contains("\"style\":null", saved.Payload);
            var envelope = new DataEnvelope(saved.Type, saved.SchemaVersion, saved.Payload.Replace(",\"style\":null", string.Empty)); // bản vẽ lưu trước khi có "style"

            ProjectSettings copy = SettingsStorage.Serializer.Unwrap(envelope);

            Assert.NotNull(copy.Dim.Style);
            Assert.Equal("M-Dim_1.50", copy.Dim.Style.NameFor(50));
        }
    }
}
