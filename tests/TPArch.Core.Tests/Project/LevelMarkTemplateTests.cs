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
            double h = LevelMarkTemplates.TriangleLine; // vạch cos (mẫu level_sec của người dùng: y = 4 mm giấy)
            DeployAttribute cos = mark.Attributes.Single(a => a.Tag == LevelMarkTemplates.CosTag);
            DeployAttribute name = mark.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag);
            Assert.Equal("+3.600", cos.Value);
            Assert.Equal("TẦNG 2", name.Value);
            Assert.True(cos.Position.Y > h); // trên vạch
            Assert.True(name.Position.Y + name.Height < h); // dưới vạch
            // Kích thước đo từ ký hiệu mẫu 1/100 của người dùng (25/11): chữ cos 2,6 / tên 2,0 mm giấy, Arial; tên ngay trên vạch cao độ.
            Assert.Equal(2.6, cos.Height, 6);
            Assert.Equal(2.0, name.Height, 6);
            Assert.Equal("Arial", cos.TextStyle);
            Assert.Equal(new Vector2(3.765, 5.4), cos.Position);
            Assert.Equal(0.3, name.Position.Y, 6);
            Assert.Contains(mark.Lines, l => l.Start == Vector2.Zero && System.Math.Abs(l.End.Y - LevelMarkTemplates.TriangleStem) < 1e-9); // gạch đứng
            Assert.True(cos.Position.X > 0 && !cos.RightAligned);
            Assert.NotEmpty(mark.Fills); // tô nửa tam giác
        }

        [Fact]
        public void Circle_Is_Quartered_With_Two_Filled_Quarters_And_Left_Mirrors()
        {
            DeploySymbol right = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, "±0.000", "TẦNG 1", true, false, 50);
            DeploySymbol left = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, "±0.000", "TẦNG 1", false, true, 50);

            Assert.Equal(new[] { 2.0, 5.0 / 3 }, right.Circles.Select(c => c.Radius)); // vòng R2 + R1,667 (mẫu level_elev)
            Assert.Equal(new Vector2(2.5, 1.0), right.Attributes.Single(a => a.Tag == LevelMarkTemplates.CosTag).Position);
            Assert.Equal(new Vector2(2.5, -3.1), right.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag).Position);
            Assert.Equal(12, right.Fills.Count); // 2 ô × 6 tam giác
            Assert.All(right.Fills, f => Assert.Equal(3, f.Count)); // vùng tô ký hiệu = Solid ≤ 4 đỉnh
            Assert.True(left.Attributes.All(a => a.RightAligned && a.Position.X < 0)); // lật sang trái
            Assert.Equal(string.Empty, left.Attributes.Single(a => a.Tag == LevelMarkTemplates.NameTag).Value); // ẩn tên — thuộc tính vẫn có
            Assert.NotEqual(right.BlockName, left.BlockName);
            Assert.Equal(LevelMarkTemplates.Triangle, LevelMarkTemplates.Normalize("lạ"));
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
    }
}
