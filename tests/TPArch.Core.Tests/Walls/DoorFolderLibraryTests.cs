using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    public class DoorFolderLibraryTests
    {
        private static BulgePoint P(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        private static DoorSample Elevation(double width = 900, double height = 2100)
        {
            var shapes = new List<DoorSampleShape>
            {
                DoorSampleShape.Curve(new[] { P(0, 0), P(width, 0), P(width, height), P(0, height) }, true),
                DoorSampleShape.Curve(new[] { P(50, 0), P(width - 50, 0), P(width - 50, height - 50), P(50, height - 50) }, true),
            };
            return DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;
        }

        [Fact]
        public void Sections_have_numbered_folders_in_order_and_round_trip()
        {
            Assert.Equal(new[] { "1 Mat bang", "2 Mat dung", "3 Mat cat", "4 Bo cua" }, DoorLibrarySection.All.Select(DoorLibrarySection.Folder));
            foreach (string section in DoorLibrarySection.All)
            {
                Assert.Equal(section, DoorLibrarySection.FromFolder(DoorLibrarySection.Folder(section)));
            }

            Assert.Equal(DoorLibrarySection.Set, DoorLibrarySection.FromFolder("4 BO CUA"));
            Assert.Null(DoorLibrarySection.FromFolder("_Block"));
            Assert.True(DoorLibrarySection.IsView(DoorViewKind.Plan));
            Assert.False(DoorLibrarySection.IsView(DoorLibrarySection.Set));
        }

        [Theory]
        [InlineData(DoorSymbol.Window, DoorFolderLibrary.WindowGroup)]
        [InlineData(DoorSymbol.Glass, DoorFolderLibrary.WindowGroup)]
        [InlineData(DoorSymbol.Hole, DoorFolderLibrary.HoleGroup)]
        [InlineData(DoorSymbol.Door2, DoorFolderLibrary.DoorGroup)]
        [InlineData("", DoorFolderLibrary.DoorGroup)]
        public void Default_group_follows_door_symbol(string symbol, string group) =>
            Assert.Equal(group, DoorFolderLibrary.DefaultGroup(symbol));

        [Theory]
        [InlineData("Cửa gỗ 900", "Cửa gỗ 900")]
        [InlineData("D1: 900/2200?", "D1- 900-2200-")]
        [InlineData("  tên. . ", "tên")]
        [InlineData("CON", "CON_")]
        [InlineData("", "Mau cua")]
        [InlineData("???", "Mau cua")]
        public void Safe_name_keeps_vietnamese_and_strips_windows_forbidden(string input, string expected) =>
            Assert.Equal(expected, DoorFolderLibrary.SafeName(input));

        [Fact]
        public void Safe_name_is_capped()
        {
            Assert.Equal(80, DoorFolderLibrary.SafeName(new string('a', 200)).Length);
        }

        [Fact]
        public void Unique_name_ignores_case_like_windows()
        {
            Assert.Equal("Cửa (3)", DoorFolderLibrary.UniqueName("Cửa", new[] { "cửa", "CỬA (2)" }));
            Assert.Equal("Mới", DoorFolderLibrary.UniqueName("Mới", new[] { "Cũ" }));
        }

        [Fact]
        public void Item_path_is_section_group_name()
        {
            string path = DoorFolderLibrary.ItemPath(@"G:\Drive\TP_Doors", DoorViewKind.Elevation, "Cửa đi", "D1/gỗ");
            Assert.Equal(System.IO.Path.Combine(@"G:\Drive\TP_Doors", "2 Mat dung", "Cửa đi", "D1-gỗ.dwg"), path);
        }

        [Theory]
        [InlineData(@"1 Mat bang\Cửa đi\Cánh gỗ.dwg", DoorViewKind.Plan, "Cửa đi", "Cánh gỗ")]
        [InlineData(@"4 Bo cua\Lẻ.DWG", DoorLibrarySection.Set, "", "Lẻ")]
        [InlineData("3 Mat cat/Ô trống/Lỗ.dwg", DoorViewKind.Section, "Ô trống", "Lỗ")]
        public void Parse_reads_section_group_and_name(string relative, string section, string group, string name)
        {
            Assert.True(DoorFolderLibrary.TryParse(relative, out string s, out string g, out string n));
            Assert.Equal(section, s);
            Assert.Equal(group, g);
            Assert.Equal(name, n);
        }

        [Theory]
        [InlineData(@"_Block\x.dwg")]
        [InlineData(@"1 Mat bang\a\b\c.dwg")]
        [InlineData(@"1 Mat bang\Cửa đi\ghi chú.txt")]
        [InlineData("x.dwg")]
        public void Parse_rejects_files_outside_the_four_sections(string relative) =>
            Assert.False(DoorFolderLibrary.TryParse(relative, out _, out _, out _));

        [Fact]
        public void Part_entry_round_trips_through_json_and_exposes_sample()
        {
            DoorSample sample = Elevation();
            DoorLibraryRecord entry = DoorLibraryRecord.ForPart(DoorViewKind.Elevation, "Pano", sample, DoorDepthPlacement.Center);
            DoorLibraryRecord back = JsonCodec.Deserialize<DoorLibraryRecord>(JsonCodec.Serialize(entry));

            Assert.Equal(entry.Id, back.Id);
            Assert.Equal(DoorViewKind.Elevation, back.Kind);
            Assert.False(back.IsSet);
            Assert.Null(back.Placement); // vị trí trong tường chỉ thuộc mặt bằng
            Assert.NotNull(back.SampleOf(DoorViewKind.Elevation));
            Assert.Null(back.SampleOf(DoorViewKind.Plan));
            Assert.Equal((900d, 2100d), back.Size);
            Assert.Empty(back.Validate());
            Assert.NotSame(sample, entry.Sample); // chép, không giữ tham chiếu mẫu của cửa
        }

        [Fact]
        public void Set_entry_shares_id_with_model_and_returns_each_view()
        {
            DoorModel model = DoorModel.CreateNew("Bộ D1");
            model.Width = 800;
            model.Height = 2200;
            model.Style.SetSample(DoorViewKind.Elevation, Elevation(800, 2200));
            model.Style.DepthPlacement = DoorDepthPlacement.Other;

            DoorLibraryRecord entry = DoorLibraryRecord.ForSet(model);
            DoorLibraryRecord back = JsonCodec.Deserialize<DoorLibraryRecord>(JsonCodec.Serialize(entry));

            Assert.True(back.IsSet);
            Assert.Equal(model.Id, back.Id);
            Assert.Equal(model.Id, back.Model!.Id);
            Assert.NotNull(back.SampleOf(DoorViewKind.Elevation));
            Assert.Null(back.SampleOf(DoorViewKind.Section));
            Assert.Equal(DoorDepthPlacement.Other, back.PlacementOrEmpty);
            Assert.Equal((800d, 2200d), back.Size);
        }

        [Fact]
        public void Clone_with_new_id_keeps_model_id_in_step()
        {
            DoorLibraryRecord entry = DoorLibraryRecord.ForSet(DoorModel.CreateNew("A"));
            DoorLibraryRecord copy = entry.Clone(newId: true);
            Assert.NotEqual(entry.Id, copy.Id);
            Assert.Equal(copy.Id, copy.Model!.Id);
        }

        [Fact]
        public void Validate_reports_empty_part_and_set_without_model()
        {
            Assert.NotEmpty(new DoorLibraryRecord { Kind = DoorViewKind.Plan }.Validate());
            Assert.NotEmpty(new DoorLibraryRecord { Kind = DoorLibrarySection.Set }.Validate());
            Assert.NotEmpty(new DoorLibraryRecord { Kind = "xx" }.Validate());
        }

        [Fact]
        public void Migrate_groups_by_symbol_and_avoids_duplicate_file_names()
        {
            var old = new DoorLibrary();
            DoorModel a = DoorModel.CreateNew("Cửa gỗ");
            DoorModel b = DoorModel.CreateNew("cửa gỗ");
            DoorModel w = DoorModel.CreateNew("S1");
            w.DoorTypeId = "window";
            DoorModel hole = DoorModel.CreateNew("Lỗ");
            hole.Symbol = DoorSymbol.Hole;
            old.Models.AddRange(new[] { a, b, w, hole });

            List<DoorLibraryMigration> plan = DoorFolderLibrary.Migrate(old, DoorSymbol.Guess);

            Assert.Equal(4, plan.Count);
            Assert.Equal(new[] { "Cửa gỗ", "cửa gỗ (2)" }, plan.Where(p => p.Group == DoorFolderLibrary.DoorGroup).Select(p => p.Name));
            Assert.Equal(DoorFolderLibrary.WindowGroup, plan[2].Group);
            Assert.Equal(DoorFolderLibrary.HoleGroup, plan[3].Group);
            Assert.All(plan, p => Assert.True(p.Entry.IsSet));
            Assert.Equal(a.Id, plan[0].Entry.Id); // cửa đã đặt theo model cũ vẫn nhận ra
            Assert.Equal("cửa gỗ (2)", plan[1].Entry.Model!.Name);
        }

        [Fact]
        public void Cache_hits_only_when_size_and_time_match_and_resets_on_new_root()
        {
            var cache = new DoorLibraryCache { Root = @"C:\A\TP_Doors" };
            DoorLibraryRecord entry = DoorLibraryRecord.ForSet(DoorModel.CreateNew("X"));
            cache.Put(@"4 Bo cua\Cửa đi\X.dwg", 100, 5, entry);

            Assert.NotNull(cache.Lookup(@"4 BO CUA\cửa đi\X.dwg", 100, 5));
            Assert.Null(cache.Lookup(@"4 Bo cua\Cửa đi\X.dwg", 100, 6));
            Assert.Null(cache.Lookup(@"4 Bo cua\Cửa đi\X.dwg", 101, 5));

            cache.Put(@"4 Bo cua\Cửa đi\X.dwg", 120, 9, null);
            Assert.Single(cache.Files);
            Assert.Null(cache.Lookup(@"4 Bo cua\Cửa đi\X.dwg", 120, 9)!.Entry);

            Assert.Same(cache, cache.For(@"c:\a\tp_doors"));
            Assert.Empty(cache.For(@"G:\Drive\TP_Doors").Files);

            Assert.Equal(1, cache.Prune(new string[0]));
            Assert.Empty(cache.Files);
        }

        [Fact]
        public void Cache_round_trips_through_json()
        {
            var cache = new DoorLibraryCache { Root = "R" };
            cache.Put("1 Mat bang\\a.dwg", 1, 2, DoorLibraryRecord.ForPart(DoorViewKind.Elevation, "a", Elevation()));
            DoorLibraryCache back = JsonCodec.Deserialize<DoorLibraryCache>(JsonCodec.Serialize(cache));
            Assert.Equal("R", back.Root);
            Assert.NotNull(back.Lookup("1 Mat bang\\a.dwg", 1, 2)?.Entry?.Sample);
        }
    }
}
