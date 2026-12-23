using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class LevelMarkTemplateTests
    {
        [Fact]
        public void Triangle_Has_Vertex_At_Point_Cos_Above_Line_Name_Below_In_Paper_Mm()
        {
            DeploySymbol mark = LevelMarkTemplates.Build(LevelMarkTemplates.Triangle, new Vector2(100, 200), "+3.600", "TẦNG 2", true, false, 25);

            Assert.Equal(DeploySymbolKinds.Level, mark.Kind);
            Assert.Equal(25, mark.Scale);
            Assert.Contains(mark.Lines, l => l.Start == Vector2.Zero || l.End == Vector2.Zero); // mũi tam giác tại điểm đo
            double h = LevelMarkTemplates.TriangleLine; // vạch cos (10/12 — mẫu người dùng sửa: y = 4,0 mm giấy; trước 2,778)
            DeployAttribute cos = mark.Attributes.Single(a => a.Tag == LevelMarkTemplates.CosTag);
            DeployAttribute name = mark.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag);
            Assert.Equal("+3.600", cos.Value);
            Assert.Equal("TẦNG 2", name.Value);
            Assert.True(cos.Position.Y > h); // trên vạch
            Assert.True(name.Position.Y + name.Height < h); // dưới vạch
            // Kích thước đo từ bản chèn mẫu của người dùng (25/11): 1/25 chữ cos 62,5 factor 0,8 = 2,5 mm giấy, Arial; tên cùng cỡ.
            Assert.Equal(2.5, cos.Height, 6);
            Assert.Equal(2.5, name.Height, 6); // 25/11 lượt 3: tên dưới vạch cao bằng số cos
            Assert.Equal(0.8, cos.WidthFactor, 6);
            Assert.Equal(0.8, name.WidthFactor, 6);
            Assert.Equal("Arial", cos.TextStyle);
            Assert.Equal(new Vector2(3.24, 5.0), cos.Position);
            Assert.Equal(0.55, name.Position.Y, 6);
            Assert.True(name.Position.Y > 0.5 && name.Position.Y + name.Height < h - 0.8); // tên GIỮA mũi và vạch cos: không chạm nét cao độ qua mũi (hình 1, 10/12)
            Assert.Equal(4.0, LevelMarkTemplates.TriangleLine, 6);
            Assert.Equal(7.25, LevelMarkTemplates.TriangleStem, 6);
            Assert.Contains(mark.Lines, l => System.Math.Abs(l.Start.Y - LevelMarkTemplates.TriangleHeight) < 1e-9
                && System.Math.Abs(System.Math.Abs(l.End.X - l.Start.X) - (2 * LevelMarkTemplates.TriangleHalf)) < 1e-9); // cạnh trên rộng 4,902
            Assert.Equal(23.5294 * 1.73611, LevelMarkTemplates.TriangleHeight * mark.Scale, 1); // 1/25: tam giác cao như level_sec1 chèn Scale 1,736
            Assert.Contains(mark.Lines, l => l.Start == Vector2.Zero && System.Math.Abs(l.End.Y - LevelMarkTemplates.TriangleStem) < 1e-9); // gạch đứng
            Assert.True(cos.Position.X > 0 && !cos.RightAligned);
            Assert.Single(mark.HatchLoops); // tô nửa tam giác = hatch xám (như mẫu), không Solid ByBlock
            Assert.Empty(mark.Fills);
        }

        [Fact]
        public void Circle_Is_Quartered_With_Two_Filled_Quarters_And_Left_Mirrors()
        {
            DeploySymbol right = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, "±0.000", "TẦNG 1", true, false, 50);
            DeploySymbol left = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, "±0.000", "TẦNG 1", false, true, 50);

            Assert.Equal(new[] { 2.0, 5.0 / 3 }, right.Circles.Select(c => c.Radius)); // vòng R2 + R1,667 (mẫu level_elev)
            Assert.Equal(new Vector2(3.0, 1.0), right.Attributes.Single(a => a.Tag == LevelMarkTemplates.CosTag).Position);
            Assert.Equal(new Vector2(3.0, -3.1), right.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag).Position);
            Assert.Equal(2, right.HatchLoops.Count); // 2 ô tô xám (hatch như mẫu level_elev)
            Assert.All(right.HatchLoops, l => Assert.Equal(Vector2.Zero, l[0])); // quạt từ tâm
            Assert.True(left.Attributes.All(a => a.RightAligned && a.Position.X < 0)); // lật sang trái
            Assert.Equal(string.Empty, left.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag).Value); // ẩn tên — thuộc tính vẫn có
            Assert.NotEqual(right.BlockName, left.BlockName);
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkTemplates.Normalize("lạ"));
        }

        [Fact]
        public void Circle_Quarter_Fill_Stays_A_Quarter_When_Chords_Become_Arcs_With_Paper_Tolerance()
        {
            // 25/11 (ảnh người dùng: ô tô thành đốm tràn ra ngoài vòng): ký hiệu vẽ theo mm giấy (R1,667) → sai số gộp cung mặc định 0,6 mm làm tâm quạt "nằm trên cung".
            DeploySymbol mark = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, "±0.000", "TẦNG 1", true, false, 100);
            List<Vector2> quarter = mark.HatchLoops[0];

            List<BulgePoint> fitted = ArcFit.Compress(quarter, true, 0.01);
            Assert.Equal(3, fitted.Count); // tâm → cung 90° → về tâm
            Assert.Equal(System.Math.Tan(System.Math.PI / 8), fitted.Max(p => System.Math.Abs(p.Bulge)), 6);
            double area = System.Math.Abs(ArcFit.SignedArea(fitted));
            Assert.Equal(System.Math.PI * LevelMarkTemplates.CircleInner * LevelMarkTemplates.CircleInner / 4, area, 6); // đúng ¼ vòng trong

            double wrong = System.Math.Abs(ArcFit.SignedArea(ArcFit.Compress(quarter, true)));
            Assert.NotEqual(area, wrong, 3); // sai số mặc định (mm thật) không dùng được cho hình mm giấy
        }

        [Fact]
        public void Plan_Marks_Default_To_Circle_And_Have_Their_Own_Shared_Template()
        {
            var settings = new List<DeployLevelMarkSetting>();
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(settings, "plan", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Floor, 0, "±0.000", string.Empty).Template);
            // Đồng bộ đổi mẫu cos mặt bằng → chỉ mục "*mb", mặt cắt giữ tam giác.
            LevelMarkRules.Spread(settings, _ => 0, new LevelMarkEdit { View = "plan", Kind = LevelMarkRules.Plan, Template = LevelMarkTemplates.Triangle });
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "plan", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Floor, 0, "±0.000", string.Empty).Template);
            LevelMarkRules.Spread(settings, _ => 0, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Floor, Template = LevelMarkTemplates.Circle });
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "plan", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
            LevelMarkRules.Spread(settings, _ => 0, new LevelMarkEdit { View = "plan", Kind = LevelMarkRules.Plan, Left = true });
            Assert.True(LevelMarkRules.LeftSide(settings, "plan", LevelMarkRules.Plan));
            Assert.False(LevelMarkRules.LeftSide(settings, "A", LevelMarkRules.Floor));
        }

        [Fact]
        public void Resolve_Uses_Shared_Template_Elevation_Text_Then_Own_Mark()
        {
            var settings = new List<DeployLevelMarkSetting>
            {
                new DeployLevelMarkSetting { Key = LevelMarkRules.Shared, Template = LevelMarkTemplates.Circle, Left = true },
                new DeployLevelMarkSetting { Key = LevelMarkRules.ElevationKey(3600), Name = "TẦNG LỬNG", Cos = "+3.600 (TCN)" },
            };

            LevelMarkLook upper = LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Upper, 3600, "+3.600", "TẦNG 2");
            Assert.Equal(LevelMarkTemplates.Circle, upper.Template);
            Assert.Equal("TẦNG LỬNG", upper.Name);
            Assert.Equal("+3.600 (TCN)", upper.Cos);
            Assert.True(upper.NameManual && upper.CosManual && !upper.Own);
            LevelMarkLook floor = LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Floor, 0, "±0.000", "TẦNG 1");
            Assert.Equal("TẦNG 1", floor.Name); // tự = tên tầng
            Assert.False(floor.CosManual);
            Assert.True(LevelMarkRules.LeftSide(settings, "A"));

            // Riêng: chỉ ký hiệu A/upper dùng mục riêng; hình B vẫn theo chung.
            settings.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.MarkKey("A", LevelMarkRules.Upper), Own = true, Template = LevelMarkTemplates.Triangle, NameHidden = true });
            settings.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.ViewKey("A"), Own = true, Left = false });
            LevelMarkLook own = LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Upper, 3600, "+3.600", "TẦNG 2");
            Assert.True(own.Own);
            Assert.Equal(LevelMarkTemplates.Triangle, own.Template);
            Assert.False(own.ShowName);
            Assert.Equal("+3.600", own.Cos); // mục riêng chưa gõ cos → tự
            Assert.False(LevelMarkRules.LeftSide(settings, "A"));
            Assert.True(LevelMarkRules.LeftSide(settings, "B"));
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(settings, "B", LevelMarkRules.Upper, 3600, "+3.600", "TẦNG 2").Template);
            Assert.Same(settings[0], LevelMarkRules.GetOrAdd(settings, LevelMarkRules.Shared));
            Assert.Equal("lv:-50", LevelMarkRules.ElevationKey(-49.6));
        }

        /// <summary>23/12: bỏ nút gạt Đồng bộ | Riêng — sửa một ký hiệu cos chỉ đổi ký hiệu đó.</summary>
        [Fact]
        public void Editing_One_Mark_Changes_Only_That_Mark_And_Keeps_What_It_Showed()
        {
            var a = new List<DeployLevelMarkSetting>
            {
                new DeployLevelMarkSetting { Key = LevelMarkRules.Shared, Template = LevelMarkTemplates.Circle, Left = true },
                new DeployLevelMarkSetting { Key = LevelMarkRules.ElevationKey(3600), Name = "MÁI" },
                new DeployLevelMarkSetting { Key = "A/upper", Template = LevelMarkTemplates.Triangle, Name = "CŨ" }, // từng Riêng rồi về Đồng bộ: mục cũ không được sống lại
            };

            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Cos = "+3.550" });
            LevelMarkLook edited = LevelMarkRules.Resolve(a, "A", LevelMarkRules.Upper, 3600, "+3.600", "TẦNG 2");
            Assert.Equal("+3.550", edited.Cos);
            Assert.Equal("MÁI", edited.Name);
            Assert.Equal(LevelMarkTemplates.Circle, edited.Template);
            Assert.True(LevelMarkRules.LeftSide(a, "A", LevelMarkRules.Upper));

            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Left = false });
            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Template = LevelMarkTemplates.Triangle });
            Assert.False(LevelMarkRules.LeftSide(a, "A", LevelMarkRules.Upper));
            Assert.True(LevelMarkRules.LeftSide(a, "A", LevelMarkRules.Floor)); // ký hiệu khác cùng hình đứng yên
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(a, "A", LevelMarkRules.Floor, 0, "±0.000", "TẦNG 1").Template);
            LevelMarkLook other = LevelMarkRules.Resolve(a, "B", LevelMarkRules.Upper, 3600, "+3.600", "TẦNG 2");
            Assert.Equal("+3.600", other.Cos);
            Assert.False(other.Own);

            // Về số tự theo mô hình: sàn đổi cao độ thì chữ đổi theo.
            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, AutoCos = true });
            Assert.Equal("+3.900", LevelMarkRules.Resolve(a, "A", LevelMarkRules.Upper, 3900, "+3.900", "TẦNG 2").Cos);
        }

        [Fact]
        public void Spread_Changes_Only_The_Edited_Parameter_Everywhere()
        {
            var a = new List<DeployLevelMarkSetting>();
            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Name = "MÁI" });
            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "B", Kind = LevelMarkRules.Floor, Elevation = 0, Cos = "+0.050" });
            LevelMarkRules.ApplyToMark(a, new LevelMarkEdit { View = "plan", Kind = LevelMarkRules.Plan, Elevation = 0, NameHidden = true });
            double? At(string kind) => kind == LevelMarkRules.Upper ? 3600 : 0;

            // Mẫu / phía: mọi ký hiệu mặt cắt, kể cả đã sửa riêng; chữ riêng của chúng và cos mặt bằng giữ nguyên.
            var look = new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Template = LevelMarkTemplates.Circle, Left = true };
            Assert.True(LevelMarkRules.Spread(a, At, look));
            Assert.False(LevelMarkRules.Spread(a, At, look)); // lan lần nữa: không còn gì đổi → không vẽ lại
            foreach ((string view, string kind, double at) in new[] { ("A", LevelMarkRules.Upper, 3600.0), ("B", LevelMarkRules.Floor, 0), ("C", LevelMarkRules.Upper, 3600) })
            {
                Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(a, view, kind, at, "x", "y").Template);
                Assert.True(LevelMarkRules.LeftSide(a, view, kind));
            }

            Assert.Equal("+0.050", LevelMarkRules.Resolve(a, "B", LevelMarkRules.Floor, 0, "±0.000", "y").Cos);
            Assert.False(LevelMarkRules.LeftSide(a, "plan", LevelMarkRules.Plan));

            // Bộ chưa đặt gì, mẫu đang mặc định tam giác: lan "tam giác" không tính là đổi (khỏi vẽ lại).
            Assert.False(LevelMarkRules.Spread(new List<DeployLevelMarkSetting>(), At, new LevelMarkEdit { Kind = LevelMarkRules.Floor, Template = LevelMarkTemplates.Triangle }));

            // Tên: chỉ ký hiệu cùng cao độ.
            Assert.True(LevelMarkRules.Spread(a, At, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Name = "SÂN THƯỢNG" }));
            Assert.Equal("SÂN THƯỢNG", LevelMarkRules.Resolve(a, "A", LevelMarkRules.Upper, 3600, "x", "y").Name);
            Assert.Equal("SÂN THƯỢNG", LevelMarkRules.Resolve(a, "C", LevelMarkRules.Upper, 3600, "x", "y").Name);
            Assert.Equal("y", LevelMarkRules.Resolve(a, "B", LevelMarkRules.Floor, 0, "x", "y").Name);
        }

        [Fact]
        public void Old_Drawing_View_Side_Is_Still_Read_And_Follows_A_Spread()
        {
            var a = new List<DeployLevelMarkSetting>
            {
                new DeployLevelMarkSetting { Key = "A/floor", Own = true, Template = LevelMarkTemplates.Triangle },
                new DeployLevelMarkSetting { Key = "A/*", Own = true, Left = true },
            };

            Assert.True(LevelMarkRules.LeftSide(a, "A", LevelMarkRules.Floor));
            Assert.True(LevelMarkRules.Spread(a, _ => 0, new LevelMarkEdit { View = "B", Kind = LevelMarkRules.Upper, Left = false }));
            Assert.False(LevelMarkRules.LeftSide(a, "A", LevelMarkRules.Floor));
        }

        [Fact]
        public void Level_Mark_Settings_Survive_Json()
        {
            var deploy = new RoomDeploy();
            deploy.LevelMarks.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.Shared, Template = LevelMarkTemplates.Circle, Left = true });
            deploy.LevelMarks.Add(new DeployLevelMarkSetting { Key = "A/upper", Own = true, Name = "MÁI" });

            RoomDeploy back = TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>(TPArch.Core.Persistence.JsonCodec.Serialize(deploy));
            Assert.Equal(2, back.LevelMarks.Count);
            Assert.True(back.LevelMarks[0].Left);
            Assert.Null(back.LevelMarks[0].Name);
            Assert.Equal("MÁI", back.LevelMarks[1].Name);
            Assert.NotSame(deploy.LevelMarks[0], deploy.Clone().LevelMarks[0]);
            Assert.Empty(TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>("{}").LevelMarks);
        }

        /// <summary>07/12: MỘT mẫu ký hiệu cos mặt cắt cho cả bản vẽ — trục cos tab Trục & Cos ↔ mục chung "*" của bộ triển khai.</summary>
        [Fact]
        public void Shared_Section_Template_Reads_And_Sets_Only_When_It_Changes()
        {
            var settings = new List<DeployLevelMarkSetting>();
            Assert.Null(LevelMarkRules.SharedSectionTemplate(settings));
            Assert.Null(LevelMarkRules.SharedSectionTemplate(null));
            Assert.False(LevelMarkRules.SetSharedSectionTemplate(settings, LevelMarkTemplates.Triangle)); // mặc định mặt cắt đã là tam giác → không ghi gì
            Assert.Empty(settings);

            Assert.True(LevelMarkRules.SetSharedSectionTemplate(settings, LevelMarkTemplates.Circle));
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.SharedSectionTemplate(settings));
            Assert.False(LevelMarkRules.SetSharedSectionTemplate(settings, LevelMarkTemplates.Circle));
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Floor, 0, "±0.000", "Tầng 1").Template);

            Assert.True(LevelMarkRules.SetSharedSectionTemplate(settings, "lạ")); // mẫu lạ → tam giác
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.SharedSectionTemplate(settings));
        }

        [Fact]
        public void Shared_Section_Template_Leaves_Plan_Marks_And_Own_Marks_Alone()
        {
            var settings = new List<DeployLevelMarkSetting>
            {
                new DeployLevelMarkSetting { Key = "A/upper", Own = true, Template = LevelMarkTemplates.Triangle },
            };

            Assert.True(LevelMarkRules.SetSharedSectionTemplate(settings, LevelMarkTemplates.Circle));
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Upper, 3600, "+3.600", "Tầng 2").Template); // ký hiệu Riêng giữ
            Assert.Null(LevelMarkRules.Find(settings, LevelMarkRules.SharedPlan)); // cos mặt bằng có mục chung riêng
            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Resolve(settings, "MB", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
        }

        [Fact]
        public void Only_A_Spread_Section_Template_Is_Passed_On_To_Level_Axes()
        {
            LevelMarkEdit Edit(string kind, string? template = LevelMarkTemplates.Circle) => new LevelMarkEdit { View = "A", Kind = kind, Template = template };

            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.SpreadSectionTemplate(Edit(LevelMarkRules.Floor)));
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.SpreadSectionTemplate(Edit(LevelMarkRules.Upper, "lạ")));
            Assert.Null(LevelMarkRules.SpreadSectionTemplate(Edit(LevelMarkRules.Plan))); // cos mặt bằng
            Assert.Null(LevelMarkRules.SpreadSectionTemplate(Edit(LevelMarkRules.Floor, null))); // đổi tên / số cos
            Assert.Null(LevelMarkRules.SpreadSectionTemplate(null));
        }

        [Fact]
        public void Level_Axis_Template_Is_Its_Own_Or_The_Shared_One()
        {
            var look = new LevelAxisLook { Template = LevelMarkTemplates.Circle };
            var axis = new LevelAxis();
            Assert.Equal(LevelMarkTemplates.Circle, axis.TemplateOr(look));
            axis.Template = LevelMarkTemplates.Triangle;
            Assert.Equal(LevelMarkTemplates.Triangle, axis.TemplateOr(look));
            LevelAxis back = TPArch.Core.Persistence.JsonCodec.Deserialize<LevelAxis>(TPArch.Core.Persistence.JsonCodec.Serialize(axis));
            Assert.Equal(LevelMarkTemplates.Triangle, back.TemplateOr(look));
            Assert.Equal(LevelMarkTemplates.Triangle, TPArch.Core.Persistence.JsonCodec.Deserialize<LevelAxis>("{}").TemplateOr(null));
        }
    }
}
