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
            LevelMarkRules.Apply(settings, new[] { settings }, new LevelMarkEdit { View = "plan", Kind = LevelMarkRules.Plan, Template = LevelMarkTemplates.Triangle });
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "plan", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "A", LevelMarkRules.Floor, 0, "±0.000", string.Empty).Template);
            LevelMarkRules.Apply(settings, new[] { settings }, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Floor, Template = LevelMarkTemplates.Circle });
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Resolve(settings, "plan", LevelMarkRules.Plan, 0, "±0.000", string.Empty).Template);
            LevelMarkRules.Apply(settings, new[] { settings }, new LevelMarkEdit { View = "plan", Kind = LevelMarkRules.Plan, Left = true });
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

        [Fact]
        public void Apply_Shared_Writes_Every_Deploy_And_Own_Only_Target()
        {
            var a = new List<DeployLevelMarkSetting>();
            var b = new List<DeployLevelMarkSetting>();
            var all = new[] { a, b };

            Assert.True(LevelMarkRules.Apply(a, all, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Template = LevelMarkTemplates.Circle, Left = true }));
            Assert.True(LevelMarkRules.Apply(a, all, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Name = "MÁI" }));
            Assert.All(all, list =>
            {
                Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.Find(list, LevelMarkRules.Shared)!.Template);
                Assert.Equal("MÁI", LevelMarkRules.Find(list, LevelMarkRules.ElevationKey(3600))!.Name);
            });

            // Tên trống = về tự.
            LevelMarkRules.Apply(a, all, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Name = "  " });
            Assert.Null(LevelMarkRules.Find(b, LevelMarkRules.ElevationKey(3600))!.Name);

            // Riêng: chỉ bộ đang sửa.
            Assert.False(LevelMarkRules.Apply(a, all, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Cos = "+3.550", OwnMode = true }));
            Assert.Equal("+3.550", LevelMarkRules.Find(a, "A/upper")!.Cos);
            Assert.Null(LevelMarkRules.Find(b, "A/upper"));
        }

        [Fact]
        public void Own_Seeds_Once_Keeps_Old_Own_And_Side_Stays_While_Another_Mark_Is_Own()
        {
            var a = new List<DeployLevelMarkSetting> { new DeployLevelMarkSetting { Key = LevelMarkRules.Shared, Template = LevelMarkTemplates.Circle, Left = true } };
            var all = new[] { a };
            LevelMarkEdit Own(string kind, bool on) => new LevelMarkEdit { View = "A", Kind = kind, Elevation = kind == LevelMarkRules.Upper ? 3600 : 0, Own = on };

            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Upper, true)); // chép cách đang thấy
            DeployLevelMarkSetting upper = LevelMarkRules.Find(a, "A/upper")!;
            Assert.True(upper.Own);
            Assert.Equal(LevelMarkTemplates.Circle, upper.Template);
            Assert.True(LevelMarkRules.Find(a, "A/*")!.Left);
            LevelMarkRules.Apply(a, all, new LevelMarkEdit { View = "A", Kind = LevelMarkRules.Upper, Elevation = 3600, Template = LevelMarkTemplates.Triangle, OwnMode = true });

            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Floor, true));
            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Upper, false)); // tắt Riêng một ký hiệu: hình còn ký hiệu Riêng khác → phía riêng giữ
            Assert.True(LevelMarkRules.Find(a, "A/*")!.Own);
            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Upper, true)); // bật lại: giữ mục riêng cũ (tam giác), không chép lại
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.Find(a, "A/upper")!.Template);
            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Upper, false));
            LevelMarkRules.Apply(a, all, Own(LevelMarkRules.Floor, false));
            Assert.False(LevelMarkRules.Find(a, "A/*")!.Own); // không còn ký hiệu Riêng → phía về chung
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
        public void Only_A_Shared_Section_Template_Edit_Is_Passed_On_To_Level_Axes()
        {
            LevelMarkEdit Edit(string kind, bool ownMode = false, bool? own = null, string? template = LevelMarkTemplates.Circle) =>
                new LevelMarkEdit { View = "A", Kind = kind, Template = template, OwnMode = ownMode, Own = own };

            Assert.Equal(LevelMarkTemplates.Circle, LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Floor)));
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Upper, template: "lạ")));
            Assert.Null(LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Plan))); // cos mặt bằng
            Assert.Null(LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Floor, ownMode: true))); // đang Riêng
            Assert.Null(LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Floor, own: true))); // bật / tắt Riêng
            Assert.Null(LevelMarkRules.SharedSectionTemplateOf(Edit(LevelMarkRules.Floor, template: null))); // đổi tên / số cos
            Assert.Null(LevelMarkRules.SharedSectionTemplateOf(null));
        }
    }
}
