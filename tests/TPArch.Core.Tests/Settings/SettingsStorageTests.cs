using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class SettingsStorageTests
    {
        [Fact]
        public void Wrap_Unwrap_Round_Trips_All_Fields()
        {
            ProjectSettings original = TestStandards.Load();
            original.DrawingScale = 100;
            original.WallHeight.Manual = true;
            original.Materials[0].Hatch = "AR-B816";

            DataEnvelope envelope = SettingsStorage.Serializer.Wrap(original);
            ProjectSettings copy = SettingsStorage.Serializer.Unwrap(envelope);

            Assert.Equal("tpa.settings", envelope.Type);
            Assert.Equal(100, copy.DrawingScale);
            Assert.True(copy.WallHeight.Manual);
            Assert.Equal("AR-B816", copy.Materials[0].Hatch);
            Assert.Equal(original.Layers.Count, copy.Layers.Count);
            Assert.Equal(original.Naming.Rules.Count, copy.Naming.Rules.Count);
            Assert.Equal(JsonCodec.Serialize(original), JsonCodec.Serialize(copy));
        }

        [Fact]
        public void Layer_Linetype_Scale_Round_Trips_And_Is_Omitted_When_Unset()
        {
            ProjectSettings original = TestStandards.Load();
            Assert.DoesNotContain("\"ltScale\"", JsonCodec.Serialize(original)); // chưa đặt (= 1) → không ghi, file bộ chuẩn cũ giữ nguyên

            original.Layers[0].LinetypeScale = 0.5;
            ProjectSettings copy = SettingsStorage.Serializer.Unwrap(SettingsStorage.Serializer.Wrap(original));
            Assert.Equal(0.5, copy.Layers[0].LinetypeScale);
            Assert.Equal(0, copy.Layers[1].LinetypeScale);
        }

        [Fact]
        public void Clone_Is_Independent()
        {
            ProjectSettings original = TestStandards.Load();
            ProjectSettings clone = SettingsStorage.Clone(original);
            clone.Materials[0].Name = "Đã sửa";
            clone.Levels.BeamDepth = 999;

            Assert.NotEqual("Đã sửa", original.Materials[0].Name);
            Assert.Equal(400, original.Levels.BeamDepth);
        }

        [Fact]
        public void Unwrap_Json_Missing_Sections_Gets_Defaults()
        {
            var envelope = new DataEnvelope(SettingsStorage.DataType, 1, "{\"drawingScale\":100}");
            ProjectSettings settings = SettingsStorage.Serializer.Unwrap(envelope);

            Assert.Equal(100, settings.DrawingScale);
            Assert.Equal(2.5, settings.PaperTextHeightMm);
            Assert.NotNull(settings.Levels);
            Assert.NotNull(settings.Materials);
            Assert.NotNull(settings.Naming.Rules);
        }

        [Fact]
        public void GetLayer_Unknown_Id_Returns_Fallback()
        {
            LayerDefinition layer = new ProjectSettings().GetLayer("khong-co");
            Assert.Equal("TPA_KHAC", layer.Layer);
        }

        [Fact]
        public void Snapshot_Same_For_Clone_Differs_After_Change()
        {
            var saved = new ProjectSettings();
            ProjectSettings draft = SettingsStorage.Clone(saved);
            Assert.Equal(SettingsStorage.Snapshot(saved), SettingsStorage.Snapshot(draft));

            draft.DrawingScale = saved.DrawingScale + 50;
            Assert.NotEqual(SettingsStorage.Snapshot(saved), SettingsStorage.Snapshot(draft));
        }

        [Fact]
        public void Snapshot_Back_To_Saved_After_Add_Then_Remove_Material()
        {
            var saved = new ProjectSettings();
            ProjectSettings draft = SettingsStorage.Clone(saved);
            var added = new MaterialDefinition("material-x", "Vật liệu mới", string.Empty, string.Empty, 200);
            draft.Materials.Add(added);
            Assert.NotEqual(SettingsStorage.Snapshot(saved), SettingsStorage.Snapshot(draft));

            draft.Materials.Remove(added);
            Assert.Equal(SettingsStorage.Snapshot(saved), SettingsStorage.Snapshot(draft));
        }
    }
}
