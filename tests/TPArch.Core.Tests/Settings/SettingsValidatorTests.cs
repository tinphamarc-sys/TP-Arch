using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class SettingsValidatorTests
    {
        [Fact]
        public void Validate_Negative_Wall_Height_Reports_Error()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.Levels.UpperSlabElevation = 300;

            Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("Chiều cao tường"));
        }

        [Fact]
        public void Validate_Duplicate_Door_Code_Ignores_Case()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.DoorTypes.Add(new DoorTypeDefinition("door-2", "Cửa đi 2", "d"));

            Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("'D'") || e.Contains("'d'"));
        }

        [Fact]
        public void Validate_Bad_Layer_Name_And_Color()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.GetLayer(LayerIds.WallEdge).Layer = "TPA:TUONG";
            settings.GetLayer(LayerIds.Dim).Color = 0;

            var errors = SettingsValidator.Validate(settings);
            Assert.Contains(errors, e => e.Contains("TPA:TUONG"));
            Assert.Contains(errors, e => e.Contains("1–255"));
        }

        [Fact]
        public void Validate_Missing_Standard_Layer()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.Layers.RemoveAll(l => l.Id == LayerIds.Beam);

            Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains(LayerIds.Beam));
        }

        [Fact]
        public void Validate_Material_Without_Name()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.Materials.Add(new MaterialDefinition("new-1", "", "", "", 200));

            Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("chưa có tên"));
        }

        [Theory]
        [InlineData("TPA_TUONG", true)]
        [InlineData("Tường 1", true)]
        [InlineData("", false)]
        [InlineData("A/B", false)]
        [InlineData("A*B", false)]
        public void IsValidLayerName_Cases(string name, bool expected)
        {
            Assert.Equal(expected, SettingsValidator.IsValidLayerName(name));
        }
    }
}
