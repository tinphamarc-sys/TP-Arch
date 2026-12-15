using System.Collections.Generic;
using System.Linq;
using System.Text;
using TPArch.Core.Components;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Template dự án (V5, spec docs/specs/ui/free-drawing.md câu 5 + V5-1 → V5-4): tick nhóm rồi đè, kiểu của bản vẽ giữ hết, thư viện chỉ thêm.</summary>
    public class ProjectTemplatesTests
    {
        private static readonly IReadOnlyDictionary<string, DataEnvelope> NoRecords = new Dictionary<string, DataEnvelope>();

        private static ProjectSettings Settings(params (string Id, string Layer)[] layers)
        {
            var settings = new ProjectSettings();
            settings.Layers = layers.Select(l => new LayerDefinition(l.Id, l.Id, l.Layer, 7)).ToList();
            settings.Materials = new List<MaterialDefinition> { new MaterialDefinition("brick", "Gạch", "G", "ANSI31", 1) };
            return settings;
        }

        private static ProjectPackage Template(ProjectSettings settings, ProjectModel? project = null) =>
            ProjectTemplates.Create(new ProjectPackage { Drawing = "A.dwg" }, settings, project);

        private static WallType Wall(string id, string code, double thickness) => new WallType { Id = id, Code = code, Thickness = thickness };

        private static DataEnvelope Walls(params WallType[] types) => WallTypeStorage.Serializer.Wrap(new WallTypeSet { Types = types.ToList() });

        private static List<WallType> WallsOf(DataEnvelope envelope) => WallTypeStorage.Serializer.Unwrap(envelope).Types;

        [Theory]
        [InlineData("Symbols/level-marks.json", TemplateGroups.Symbols)]
        [InlineData("Symbols\\Ky_hieu_cua.dwg", TemplateGroups.Symbols)]
        [InlineData("DoorLibrary/door-library.json", TemplateGroups.Types)]
        [InlineData("DoorLibrary/TPA_DOOR_A.dwg", TemplateGroups.Types)]
        [InlineData("Furniture/may giat.dwg", TemplateGroups.Types)]
        [InlineData("RoomDeploy/presets.json", TemplateGroups.Deploy)]
        [InlineData("RoomDeploy/notes.json", TemplateGroups.Deploy)]
        [InlineData("Furniture/may giat.bak", null)]
        [InlineData("DoorLibrary/door-library.bad-20261207-101500.json", null)]
        [InlineData("Grids/grid-templates.json", null)]
        [InlineData("ui.json", null)]
        [InlineData("state.json", null)]
        [InlineData("shortcuts.json", null)]
        [InlineData("Templates/A.tpaproj", null)]
        [InlineData("Backups/A.tpaproj", null)]
        [InlineData("../Symbols/x.dwg", null)]
        public void Library_Files_Belong_To_A_Group_Or_Stay_Personal(string path, string? group) => Assert.Equal(group, ProjectTemplates.GroupOfFile(path));

        [Fact]
        public void Template_Carries_No_Project_Info_Grid_Or_File_Only_Records()
        {
            var project = new ProjectModel();
            project.Info.Name = "Nhà phố Q7";
            project.Info.Owner = "Anh A";
            project.Levels.Add(new BuildingLevel("Tầng 1", 0));
            project.Levels.Add(new BuildingLevel("Tầng 2", 3300));
            var full = new ProjectPackage { ProjectName = "Nhà phố Q7", Drawing = "A.dwg" };
            full.Records.Add(PackageRecord.From(ProjectStorage.Key, ProjectStorage.Serializer.Wrap(project)));
            full.Records.Add(new PackageRecord { Key = "TPA_PLAN_SCANS", Type = "tpa.planscans", SchemaVersion = 1, Payload = "{}" });
            full.Records.Add(new PackageRecord { Key = "TPA_LEVEL_AXES", Type = "x", SchemaVersion = 1, Payload = "{}" });
            full.Records.Add(PackageRecord.From(WallTypeStorage.Key, Walls(Wall("w1", "T150", 150))));
            full.Files.Add(PackageFile.From("Symbols/a.dwg", new byte[] { 1 }));
            full.Files.Add(PackageFile.From("ui.json", new byte[] { 2 }));
            full.Files.Add(PackageFile.From("Grids/grid-templates.json", new byte[] { 3 }));

            ProjectPackage template = ProjectTemplates.Create(full, Settings(("wall", "A_Wall")), project);

            Assert.Equal(string.Empty, template.ProjectName);
            Assert.All(template.Records, r => Assert.Contains(r.Key, ProjectTemplates.RecordKeys));
            ProjectModel stored = ProjectStorage.Serializer.Unwrap(template.Records.Single(r => r.Key == ProjectStorage.Key).ToEnvelope());
            Assert.Equal(string.Empty, stored.Info.Name);
            Assert.Equal(string.Empty, stored.Info.Owner);
            Assert.Equal(new[] { "Tầng 1", "Tầng 2" }, stored.Levels.Select(l => l.Name));
            Assert.Equal("T150", Assert.Single(WallsOf(template.Records.Single(r => r.Key == WallTypeStorage.Key).ToEnvelope())).Code);
            Assert.Equal("Symbols/a.dwg", Assert.Single(template.Files).Path);
        }

        [Fact]
        public void Template_Of_A_Drawing_On_Defaults_Still_Holds_Every_Record()
        {
            ProjectPackage template = Template(Settings(("wall", "A_Wall")));

            foreach (string key in ProjectTemplates.RecordKeys.Where(k => k != ProjectStorage.Key))
            {
                Assert.Contains(template.Records, r => r.Key == key);
            }

            Assert.DoesNotContain(template.Records, r => r.Key == ProjectStorage.Key); // chưa có tầng → không có nhóm Bảng cao độ
        }

        [Fact]
        public void Groups_Are_Listed_In_Table_Order_With_Levels_Only_When_The_Template_Has_Them()
        {
            var project = new ProjectModel();
            project.Levels.Add(new BuildingLevel("Tầng 1", 0));
            project.Levels.Add(new BuildingLevel("Tầng 2", 3300));

            List<TemplateGroupInfo> with = ProjectTemplates.Describe(Template(Settings(("wall", "A_Wall")), project));
            List<TemplateGroupInfo> without = ProjectTemplates.Describe(Template(Settings(("wall", "A_Wall"))));

            Assert.Equal(TemplateGroups.All, with.Select(g => g.Id));
            Assert.Equal("1 layer", with[0].Summary);
            Assert.Contains("2 tầng", with.Last().Summary);
            Assert.Equal(TemplateGroups.All.Where(g => g != TemplateGroups.Levels), without.Select(g => g.Id));
            Assert.All(with, g => Assert.Equal(TemplateGroups.Title(g.Id), g.Title));
        }

        [Fact]
        public void Old_Package_Without_Settings_Offers_Only_What_It_Holds()
        {
            var old = new ProjectPackage();
            old.Records.Add(PackageRecord.From(WallTypeStorage.Key, Walls(Wall("w1", "T150", 150))));

            Assert.Equal(new[] { TemplateGroups.Types }, ProjectTemplates.Describe(old).Select(g => g.Id));
        }

        [Fact]
        public void Only_Ticked_Groups_Change_And_Same_Id_Takes_The_Template()
        {
            ProjectSettings drawing = Settings(("wall", "TUONG"), ("mine", "CUA_TOI"));
            drawing.DrawingScale = 100;
            ProjectSettings source = Settings(("wall", "A_Wall"), ("door", "A_Door"));
            source.DrawingScale = 50;
            source.TitleBlock.Company = "Công ty A";

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(drawing, new ProjectModel(), NoRecords, Template(source), new[] { TemplateGroups.Layers });

            ProjectSettings next = SettingsStorage.Serializer.Unwrap(Assert.Single(written).Value);
            Assert.Equal(new[] { "A_Wall", "CUA_TOI", "A_Door" }, next.Layers.Select(l => l.Layer)); // trùng mã lấy template, mục riêng giữ, mục mới thêm cuối
            Assert.Equal(100, next.DrawingScale);
            Assert.Equal(string.Empty, next.TitleBlock.Company);
        }

        [Fact]
        public void Template_Takes_Title_Block_From_Project_Info_And_Keeps_Settings_When_Info_Is_Empty()
        {
            ProjectSettings settings = Settings(("wall", "A_Wall"));
            settings.TitleBlock.Company = "Công ty cũ";
            settings.TitleBlock.Author = "Người vẽ cũ";
            var project = new ProjectModel();
            project.Info.Company = "Công ty B";
            project.Info.Lead = "KTS Chủ trì";
            project.Info.Phase = "Thiết kế cơ sở";

            ProjectSettings stored = SettingsStorage.Serializer.Unwrap(Template(settings, project).Records.Single(r => r.Key == SettingsStorage.DictionaryKey).ToEnvelope()!);

            Assert.Equal("Công ty B", stored.TitleBlock.Company);
            Assert.Equal("Người vẽ cũ", stored.TitleBlock.Author);
            Assert.Equal("KTS Chủ trì", stored.TitleBlock.Lead);
            Assert.Equal("Thiết kế cơ sở", stored.TitleBlock.Phase);
            Assert.Equal("Công ty cũ", settings.TitleBlock.Company); // thiết lập đang dùng không bị đổi
        }

        [Fact]
        public void Title_Block_Group_Fills_Project_Info_And_Empty_Template_Field_Keeps_Current()
        {
            ProjectSettings source = Settings(("wall", "A_Wall"));
            source.TitleBlock.Company = "Công ty A";
            source.TitleBlock.Checker = "KS Kiểm tra";
            var project = new ProjectModel();
            project.Info.Name = "Nhà phố";
            project.Info.Author = "Người vẽ";

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(Settings(("wall", "A_Wall")), project, NoRecords, Template(source),
                new[] { TemplateGroups.TitleBlock });

            ProjectModel next = ProjectStorage.Serializer.Unwrap(written[ProjectStorage.Key]);
            Assert.Equal("Công ty A", next.Info.Company);
            Assert.Equal("KS Kiểm tra", next.Info.Checker);
            Assert.Equal("Người vẽ", next.Info.Author);
            Assert.Equal("Nhà phố", next.Info.Name);
            Assert.Equal(string.Empty, project.Info.Company); // bản đang dùng không bị sửa tại chỗ
        }

        [Fact]
        public void Nothing_Is_Written_When_No_Group_Is_Ticked_Or_Nothing_Differs()
        {
            ProjectSettings settings = Settings(("wall", "A_Wall"));
            ProjectPackage template = Template(settings);

            Assert.Empty(ProjectTemplates.Apply(Settings(("wall", "KHAC")), new ProjectModel(), NoRecords, template, new string[0]));
            Assert.Empty(ProjectTemplates.Apply(settings, new ProjectModel(), NoRecords, template, TemplateGroups.All.ToList()));
        }

        [Fact]
        public void Types_With_The_Same_Code_Follow_The_Template_But_Keep_The_Drawing_Id_And_Others_Stay()
        {
            ProjectSettings settings = Settings(("wall", "A_Wall"));
            var records = new Dictionary<string, DataEnvelope> { [WallTypeStorage.Key] = Walls(Wall("mine-110", "T110", 110), Wall("mine-150", "T150", 150)) };
            var full = new ProjectPackage();
            full.Records.Add(PackageRecord.From(WallTypeStorage.Key, Walls(Wall("tpl-110", "t110", 115), Wall("mine-150", "T300", 300), Wall("tpl-220", "T220", 220))));
            ProjectPackage template = ProjectTemplates.Create(full, settings, null);

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(settings, new ProjectModel(), records, template, new[] { TemplateGroups.Types });

            List<WallType> walls = WallsOf(written[WallTypeStorage.Key]);
            Assert.Equal(new[] { "t110", "T150", "T300", "T220" }, walls.Select(w => w.Code));
            Assert.Equal("mine-110", walls[0].Id);          // tường đang dùng T110 vẫn nối đúng kiểu
            Assert.Equal(115, walls[0].Thickness);          // …nhưng thông số theo template
            Assert.Equal("mine-150", walls[1].Id);          // kiểu riêng của bản vẽ giữ (V5-3)
            Assert.Equal(150, walls[1].Thickness);
            Assert.NotEqual("mine-150", walls[2].Id);       // mã trong trùng kiểu khác → cấp mã mới
            Assert.Equal("tpl-220", walls[3].Id);
        }

        [Fact]
        public void Types_Bring_Missing_Materials_Without_Overwriting_The_Drawing_Ones()
        {
            ProjectSettings drawing = Settings(("wall", "A_Wall"));
            drawing.Materials[0].Name = "Gạch của tôi";
            ProjectSettings source = Settings(("wall", "A_Wall"));
            source.Materials.Add(new MaterialDefinition("aac", "Gạch AAC", "AAC", "ANSI37", 1));

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(drawing, new ProjectModel(), NoRecords, Template(source), new[] { TemplateGroups.Types });

            ProjectSettings next = SettingsStorage.Serializer.Unwrap(written[SettingsStorage.DictionaryKey]);
            Assert.Equal(new[] { "brick", "aac" }, next.Materials.Where(m => m.Id == "brick" || m.Id == "aac").Select(m => m.Id));
            Assert.Equal("Gạch của tôi", next.FindMaterial("brick")!.Name);
        }

        [Fact]
        public void Levels_With_The_Same_Name_Keep_Id_And_Scale_And_Are_Skipped_Unless_Ticked()
        {
            var project = new ProjectModel();
            project.Info.Name = "Dự án B";
            var ground = new BuildingLevel("Tầng 1", 0) { Scale = 100 };
            var attic = new BuildingLevel("Áp mái", 9000);
            project.Levels.Add(ground);
            project.Levels.Add(attic);
            project.CurrentLevelId = attic.Id;
            var source = new ProjectModel { DefaultBeamDepth = 500 };
            source.Info.Name = "Dự án A";
            source.Levels.Add(new BuildingLevel("tầng 1", 150));
            source.Levels.Add(new BuildingLevel("Tầng 2", 3450));
            ProjectSettings settings = Settings(("wall", "A_Wall"));
            ProjectPackage template = Template(settings, source);

            Assert.Empty(ProjectTemplates.Apply(settings, project, NoRecords, template, TemplateGroups.All.Where(g => g != TemplateGroups.Levels).ToList()));
            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(settings, project, NoRecords, template, new[] { TemplateGroups.Levels });

            ProjectModel next = ProjectStorage.Serializer.Unwrap(written[ProjectStorage.Key]);
            Assert.Equal("Dự án B", next.Info.Name); // thông tin dự án không bao giờ theo template
            Assert.Equal(new[] { "tầng 1", "Tầng 2" }, next.Levels.Select(l => l.Name));
            Assert.Equal(ground.Id, next.Levels[0].Id);
            Assert.Equal(100, next.Levels[0].Scale);
            Assert.Equal(150, next.Levels[0].Elevation);
            Assert.NotEqual(attic.Id, next.Levels[1].Id);
            Assert.Equal(500, next.DefaultBeamDepth);
            Assert.Equal(string.Empty, next.CurrentLevelId); // tầng đang vẽ đã bị bỏ
        }

        [Fact]
        public void Restoring_A_Backup_Takes_Lists_Exactly()
        {
            ProjectSettings before = Settings(("wall", "TUONG"));
            var backup = new ProjectPackage();
            backup.Records.Add(PackageRecord.From(SettingsStorage.DictionaryKey, SettingsStorage.Serializer.Wrap(before)));
            backup.Records.Add(PackageRecord.From(WallTypeStorage.Key, Walls(Wall("mine-110", "T110", 110))));
            ProjectSettings now = Settings(("wall", "A_Wall"), ("door", "A_Door"));
            var records = new Dictionary<string, DataEnvelope> { [WallTypeStorage.Key] = Walls(Wall("mine-110", "T110", 115), Wall("tpl-220", "T220", 220)) };

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(now, new ProjectModel(), records, backup,
                new[] { TemplateGroups.Layers, TemplateGroups.Types }, exact: true);

            Assert.Equal("TUONG", Assert.Single(SettingsStorage.Serializer.Unwrap(written[SettingsStorage.DictionaryKey]).Layers).Layer);
            Assert.Equal(110, Assert.Single(WallsOf(written[WallTypeStorage.Key])).Thickness);
        }

        [Fact]
        public void Backup_Of_A_Drawing_Without_Levels_Restores_The_Empty_Level_Table()
        {
            ProjectSettings settings = Settings(("wall", "A_Wall"));
            var empty = new ProjectModel();
            empty.Info.Name = "Dự án B";
            ProjectPackage backup = ProjectTemplates.Create(new ProjectPackage(), settings, empty, backup: true);
            ProjectModel loaded = empty.Clone();
            loaded.Levels.Add(new BuildingLevel("Tầng 1", 0));
            loaded.Levels.Add(new BuildingLevel("Tầng 2", 3300));

            Assert.DoesNotContain(ProjectTemplates.Describe(backup), g => g.Id == TemplateGroups.Levels); // nạp thường: template không tầng → không có nhóm
            TemplateGroupInfo levels = ProjectTemplates.Describe(backup, exact: true).Last();
            Assert.Equal(TemplateGroups.Levels, levels.Id);
            Assert.Equal("chưa có tầng", levels.Summary);
            Assert.Empty(ProjectTemplates.Apply(settings, loaded, NoRecords, backup, new[] { TemplateGroups.Levels })); // nạp thường không xóa tầng

            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(settings, loaded, NoRecords, backup, new[] { TemplateGroups.Levels }, exact: true);

            ProjectModel restored = ProjectStorage.Serializer.Unwrap(Assert.Single(written).Value);
            Assert.Empty(restored.Levels);
            Assert.Equal("Dự án B", restored.Info.Name);
        }

        [Fact]
        public void Template_Of_A_Drawing_Without_Levels_Has_No_Level_Group_Unless_It_Is_A_Backup()
        {
            ProjectSettings settings = Settings(("wall", "A_Wall"));

            Assert.DoesNotContain(ProjectTemplates.Create(new ProjectPackage(), settings, new ProjectModel()).Records, r => r.Key == ProjectStorage.Key);
            Assert.Contains(ProjectTemplates.Create(new ProjectPackage(), settings, new ProjectModel(), backup: true).Records, r => r.Key == ProjectStorage.Key);
        }

        [Fact]
        public void Tool_Defaults_Work_As_A_Built_In_Template()
        {
            ProjectSettings defaults = Settings(("wall", "A_Wall"));
            ProjectSettings drawing = Settings(("wall", "TUONG"));
            drawing.DrawingScale = 100;
            ProjectPackage tool = ProjectTemplates.Defaults(defaults);

            Assert.DoesNotContain(ProjectTemplates.Describe(tool), g => g.Id == TemplateGroups.Levels);
            Dictionary<string, DataEnvelope> written = ProjectTemplates.Apply(drawing, new ProjectModel(), NoRecords, tool, new[] { TemplateGroups.Layers, TemplateGroups.Types });

            ProjectSettings next = SettingsStorage.Serializer.Unwrap(Assert.Single(written).Value); // kiểu của bản vẽ đang là mặc định → không ghi bản ghi kiểu
            Assert.Equal("A_Wall", next.Layers[0].Layer);
            Assert.Equal(100, next.DrawingScale);
        }

        [Fact]
        public void Library_Files_Are_Added_Never_Overwritten()
        {
            byte[] incoming = { 9, 9 };

            Assert.Same(incoming, ProjectTemplates.MergeLibraryFile("Symbols/a.dwg", null, incoming));
            Assert.Null(ProjectTemplates.MergeLibraryFile("Symbols/a.dwg", new byte[] { 1 }, incoming));
            Assert.Null(ProjectTemplates.MergeLibraryFile("ui.json", new byte[] { 1 }, incoming));
        }

        [Fact]
        public void Library_Index_Gains_Missing_Entries_And_Keeps_Existing_Ones()
        {
            byte[] Json(params (string Name, double Scale)[] presets)
            {
                var set = new RoomDeployPresetSet();
                set.Presets.AddRange(presets.Select(p => new RoomDeployPreset { Name = p.Name, Scale = p.Scale }));
                return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(JsonCodec.Serialize(set))).ToArray();
            }

            byte[]? merged = ProjectTemplates.MergeLibraryFile("RoomDeploy\\presets.json", Json(("WC", 25)), Json(("wc", 50), ("Phòng ngủ", 50)));

            RoomDeployPresetSet result = JsonCodec.Deserialize<RoomDeployPresetSet>(Encoding.UTF8.GetString(merged!));
            Assert.Equal(new[] { "WC", "Phòng ngủ" }, result.Presets.Select(p => p.Name));
            Assert.Equal(25, result.Presets[0].Scale);
            Assert.Null(ProjectTemplates.MergeLibraryFile("RoomDeploy/presets.json", Json(("WC", 25)), Json(("WC", 50)))); // không có gì mới → không ghi
            Assert.Null(ProjectTemplates.MergeLibraryFile("RoomDeploy/presets.json", Encoding.UTF8.GetBytes("hỏng"), Json(("WC", 50)))); // file trên máy hỏng → không đụng
        }

        [Fact]
        public void Door_Library_Adds_Only_Models_New_By_Id_And_Name()
        {
            byte[] Json(params (string Id, string Name)[] models)
            {
                var library = new DoorLibrary();
                library.Models.AddRange(models.Select(m => new DoorModel { Id = m.Id, Name = m.Name }));
                return Encoding.UTF8.GetBytes(JsonCodec.Serialize(library));
            }

            byte[]? merged = ProjectTemplates.MergeLibraryFile("DoorLibrary/door-library.json", Json(("a", "Cửa gỗ")), Json(("a", "Khác"), ("b", "cửa gỗ"), ("c", "Cửa kính")));

            DoorLibrary result = JsonCodec.Deserialize<DoorLibrary>(Encoding.UTF8.GetString(merged!));
            Assert.Equal(new[] { "Cửa gỗ", "Cửa kính" }, result.Models.Select(m => m.Name));
        }

        [Fact]
        public void Ticks_Default_To_All_But_Levels_Then_Follow_What_The_User_Left_Off()
        {
            List<TemplateGroupInfo> groups = TemplateGroups.All.Select(g => new TemplateGroupInfo(g, string.Empty)).ToList();

            Assert.Equal(TemplateGroups.All.Where(g => g != TemplateGroups.Levels), ProjectTemplates.Ticked(groups, null));
            Assert.Equal(new[] { TemplateGroups.Layers, TemplateGroups.Levels },
                ProjectTemplates.Ticked(groups.Where(g => g.Id != TemplateGroups.Materials).ToList(), TemplateGroups.All.Where(g => g != TemplateGroups.Layers && g != TemplateGroups.Levels)));
        }

        [Theory]
        [InlineData("Nhà phố 4 tầng", "Nhà phố 4 tầng.tpaproj")]
        [InlineData("  A/B:C*  ", "A_B_C_.tpaproj")]
        [InlineData("", "Template.tpaproj")]
        [InlineData("...", "Template.tpaproj")]
        public void Template_File_Name_Is_Safe(string name, string file) => Assert.Equal(file, ProjectTemplates.FileName(name));

        [Fact]
        public void Imported_Template_Never_Replaces_One_With_The_Same_Name()
        {
            Assert.Equal("Nhà phố", ProjectTemplates.UniqueName("Nhà phố", new[] { "Biệt thự" }));
            Assert.Equal("Nhà phố (3)", ProjectTemplates.UniqueName("Nhà phố.tpaproj", new[] { "nhà phố", "Nhà phố (2)" }));
        }

        [Fact]
        public void Titles_Follow_Table_Order() =>
            Assert.Equal("Layer, nét · Bảng cao độ", ProjectTemplates.Titles(new[] { TemplateGroups.Levels, TemplateGroups.Layers }));
    }
}
