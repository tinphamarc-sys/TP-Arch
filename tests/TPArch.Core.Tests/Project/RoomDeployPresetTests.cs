using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mẫu triển khai phòng TK5 (02/11): lưu / nhân bản / xóa / đổi tên / nhập, áp lên bộ + phòng, JSON.</summary>
    public class RoomDeployPresetTests
    {
        private static readonly (string Id, string Name)[] Templates = { ("t1", "Lát sàn"), ("t2", "Trần") };

        [Fact]
        public void Suggest_Name_Skips_Used()
        {
            var set = new RoomDeployPresetSet();
            Assert.Equal("Mẫu 1", RoomDeployPresetRules.SuggestName(set));
            RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = "Mẫu 1" });
            Assert.Equal("Mẫu 2", RoomDeployPresetRules.SuggestName(set));
            Assert.Equal("Mẫu 1 (2)", RoomDeployPresetRules.SuggestName(set, "Mẫu 1"));
            Assert.Equal("WC", RoomDeployPresetRules.SuggestName(set, "WC"));
        }

        [Fact]
        public void Save_Replaces_Same_Name_And_Rejects_Empty()
        {
            var set = new RoomDeployPresetSet();
            RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = "Ngủ", Scale = 50 });
            RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = " ngủ ", Scale = 30 });

            Assert.Single(set.Presets);
            Assert.Equal(30, set.Presets[0].Scale);
            Assert.Throws<System.ArgumentException>(() => RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = " " }));
        }

        [Fact]
        public void Duplicate_Delete_Rename_Keep_Default_In_Sync()
        {
            var set = new RoomDeployPresetSet();
            RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = "WC" });
            set.DefaultName = "WC";

            Assert.Equal("WC (2)", RoomDeployPresetRules.Duplicate(set, "wc")!.Name);
            Assert.Null(RoomDeployPresetRules.Rename(set, "WC", "Vệ sinh"));
            Assert.Equal("Vệ sinh", set.DefaultName);
            Assert.NotNull(RoomDeployPresetRules.Rename(set, "Vệ sinh", "WC (2)")); // trùng
            Assert.NotNull(RoomDeployPresetRules.Rename(set, "Vệ sinh", ""));
            Assert.True(RoomDeployPresetRules.Delete(set, "vệ sinh"));
            Assert.Equal(string.Empty, set.DefaultName);
            Assert.False(RoomDeployPresetRules.Delete(set, "không có"));
        }

        /// <summary>Xóa mẫu không hỏi lại mà có nút Hoàn tác: mẫu về đúng chỗ cũ, vẫn là mẫu đang dùng; tên đã bị mẫu khác lấy thì thêm số.</summary>
        [Fact]
        public void Restore_Puts_A_Deleted_Preset_Back_Where_It_Was()
        {
            var set = new RoomDeployPresetSet();
            foreach (string name in new[] { "Khách", "Ngủ", "WC" })
            {
                RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = name });
            }

            set.DefaultName = "Ngủ";
            RoomDeployPreset removed = RoomDeployPresetRules.Find(set, "Ngủ")!;
            RoomDeployPresetRules.Delete(set, "Ngủ");

            Assert.Equal("Ngủ", RoomDeployPresetRules.Restore(set, removed, 1, wasDefault: true));
            Assert.Equal(new[] { "Khách", "Ngủ", "WC" }, set.Presets.Select(p => p.Name));
            Assert.Equal("Ngủ", set.DefaultName);
            Assert.Equal("Ngủ (2)", RoomDeployPresetRules.Restore(set, removed, 99, wasDefault: false));
        }

        [Fact]
        public void From_Deploy_And_Apply_Round_Trip_By_Template_Name()
        {
            var deploy = new RoomDeploy { Layout = RoomDeployLayouts.Row, Scale = 30, ShowDims = false, PlanTemplateIds = new List<string> { "t2" } };
            var room = new Room { CeilingHeight = 2700, FloorFinishThickness = 80, CeilingThickness = 12 };
            RoomDeployPreset preset = RoomDeployPresetRules.FromDeploy("Ngủ", deploy, room, withSheet: true, Templates);

            Assert.Equal(new[] { "Trần" }, preset.PlanTemplates);
            Assert.True(preset.WithSheet);

            // Bản vẽ khác: kịch bản "Trần" có mã khác.
            var target = new RoomDeploy();
            var otherRoom = new Room { CeilingHeight = 3000 };
            RoomDeployPresetRules.Apply(preset, target, otherRoom, new[] { ("x9", "trần") });

            Assert.Equal(RoomDeployLayouts.Row, target.Layout);
            Assert.Equal(30, target.Scale);
            Assert.False(target.ShowDims);
            Assert.Equal("x9", target.PlanTemplateIds.Single());
            Assert.Equal("Ngủ", target.Preset);
            Assert.Equal(2700, otherRoom.CeilingHeight);
            Assert.Equal(80, otherRoom.FloorFinishThickness);
            Assert.Equal(12, otherRoom.CeilingThickness);
        }

        [Fact]
        public void Apply_Keeps_Room_Values_When_Preset_Has_None()
        {
            var room = new Room { CeilingHeight = 2900, FloorFinishThickness = 40, CeilingThickness = 9 };

            RoomDeployPresetRules.Apply(new RoomDeployPreset { Name = "X" }, new RoomDeploy(), room, Templates);

            Assert.Equal(2900, room.CeilingHeight);
            Assert.Equal(40, room.FloorFinishThickness);
            Assert.Equal(9, room.CeilingThickness);
        }

        [Fact]
        public void Merge_Renames_Duplicates()
        {
            var set = new RoomDeployPresetSet();
            RoomDeployPresetRules.Save(set, new RoomDeployPreset { Name = "Ngủ" });
            var imported = new RoomDeployPresetSet();
            imported.Presets.Add(new RoomDeployPreset { Name = "Ngủ" });
            imported.Presets.Add(new RoomDeployPreset { Name = "Khách" });

            Assert.Equal(2, RoomDeployPresetRules.Merge(set, imported));
            Assert.Equal(new[] { "Ngủ", "Ngủ (2)", "Khách" }, set.Presets.Select(p => p.Name));
        }

        [Fact]
        public void Json_Round_Trip_And_Bad_Input()
        {
            var set = new RoomDeployPresetSet { DefaultName = "A" };
            set.Presets.Add(new RoomDeployPreset { Name = "A", Scale = 25, PlanTemplates = new List<string> { "Trần" } });

            RoomDeployPresetSet back = RoomDeployPresetRules.FromJson(RoomDeployPresetRules.ToJson(set));

            Assert.Equal("A", back.DefaultName);
            Assert.Equal(25, back.Presets.Single().Scale);
            Assert.Equal("Trần", back.Presets[0].PlanTemplates.Single());
            Assert.Empty(RoomDeployPresetRules.FromJson("{ hỏng").Presets);
            Assert.Empty(RoomDeployPresetRules.FromJson(null).Presets);
            RoomDeployPreset empty = RoomDeployPresetRules.FromJson("{\"presets\":[{\"name\":\"B\"}]}").Presets.Single();
            Assert.Equal(50, empty.Scale);
            Assert.Equal(-1, empty.FloorFinishThickness);
            Assert.Equal(string.Empty, empty.Paper);
            Assert.Equal(DeployFrameStyles.None, empty.Frame.Style);
            Assert.Null(empty.FloorLayers);
        }

        [Fact]
        public void Preset_Carries_Paper_Frame_And_Construction_Layers()
        {
            var deploy = new RoomDeploy { Paper = "A3", Landscape = false, AutoScale = true };
            deploy.Frame.Style = DeployFrameStyles.Rounded;
            deploy.Frame.Radius = 300;
            deploy.Frame.Targets = new List<string> { "plan", "A" };
            var room = new Room { CeilingHeight = 2700, SkirtingHeight = 120 };
            room.FloorLayers.Add(new ConstructionLayer("Gỗ", "wood", 15));
            room.CeilingLayers.Add(new ConstructionLayer("Thạch cao", "gypsum", 12));

            RoomDeployPreset preset = RoomDeployPresetRules.FromJson(RoomDeployPresetRules.ToJson(new RoomDeployPresetSet
            {
                Presets = { RoomDeployPresetRules.FromDeploy("M", deploy, room, false, Templates) },
            })).Presets.Single();
            var target = new RoomDeploy();
            var other = new Room();
            RoomDeployPresetRules.Apply(preset, target, other, Templates);

            Assert.Equal("A3", target.Paper);
            Assert.False(target.Landscape);
            Assert.True(target.AutoScale);
            Assert.Equal(DeployFrameStyles.Rounded, target.Frame.Style);
            Assert.Equal(300, target.Frame.Radius);
            Assert.Equal(new[] { "plan", "A" }, target.Frame.Targets);
            Assert.Equal(15, other.FloorLayers.Single().Thickness);
            Assert.Equal(15, other.FloorFinishThickness);
            Assert.Equal(12, other.CeilingThickness);
            Assert.Equal(120, other.SkirtingHeight);
        }

        [Fact]
        public void New_Room_Name_Uses_Preset_Room_Name_Or_Default()
        {
            Assert.Equal("Phòng", RoomDeployPresetRules.NewRoomName(null));
            Assert.Equal("Phòng", RoomDeployPresetRules.NewRoomName(new RoomDeployPreset { Name = "Hồ sơ 1:50", RoomName = "  " }));
            Assert.Equal("Phòng ngủ", RoomDeployPresetRules.NewRoomName(new RoomDeployPreset { Name = "PHÒNG NGỦ", RoomName = " Phòng ngủ " }));
        }

        [Fact]
        public void Room_Name_Survives_Json_And_Old_File_Defaults_Empty()
        {
            var deploy = new RoomDeploy();
            RoomDeployPreset preset = RoomDeployPresetRules.FromDeploy("Ngủ", deploy, null, false, Templates, " Phòng ngủ ");
            Assert.Equal("Phòng ngủ", preset.RoomName);

            RoomDeployPreset back = RoomDeployPresetRules.FromJson(RoomDeployPresetRules.ToJson(new RoomDeployPresetSet { Presets = { preset } })).Presets.Single();
            Assert.Equal("Phòng ngủ", back.RoomName);
            Assert.Equal("Phòng ngủ", back.Clone().RoomName);

            // File mẫu cũ (trước 08/11) không có "roomName" → rỗng = "Phòng".
            RoomDeployPreset old = RoomDeployPresetRules.FromJson("{\"presets\":[{\"name\":\"Cũ\",\"scale\":50}],\"default\":\"Cũ\"}").Presets.Single();
            Assert.Equal(string.Empty, old.RoomName);
            Assert.Equal("Phòng", RoomDeployPresetRules.NewRoomName(old));

            // Áp mẫu KHÔNG đổi tên phòng có sẵn.
            var room = new Room { Name = "Bếp" };
            RoomDeployPresetRules.Apply(back, new RoomDeploy(), room, Templates);
            Assert.Equal("Bếp", room.Name);
        }
    }
}
