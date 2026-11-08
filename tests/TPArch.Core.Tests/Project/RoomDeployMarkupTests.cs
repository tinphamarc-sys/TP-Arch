using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Ký hiệu mặt bằng gốc của bộ triển khai (workflow v2 V3, 08/11): nét đứt ôm phòng bo góc, hướng nhìn, trích đoạn + leader, giữ sửa tay.</summary>
    public class RoomDeployMarkupTests
    {
        private static List<Vector2> Square(double size) => new List<Vector2>
        {
            new Vector2(0, 0), new Vector2(size, 0), new Vector2(size, size), new Vector2(0, size),
        };

        /// <summary>Chữ L: 6000 × 4000 bỏ góc trên phải 3000 × 2000.</summary>
        private static List<Vector2> LShape() => new List<Vector2>
        {
            new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 2000), new Vector2(3000, 2000), new Vector2(3000, 4000), new Vector2(0, 4000),
        };

        private static DeployMarkupInput Input(List<Vector2> room) => new DeployMarkupInput
        {
            Room = room,
            WallMargin = 200,
            TagAt = new Vector2(1500, 1500),
            TagLines = new[] { "PHÒNG NGỦ", "P1 · 9.00 m²", "+0.000" },
            TextHeight = 125,
            Elevations = { ("A", Math.PI / 2), ("B", 0), ("C", -Math.PI / 2), ("D", Math.PI) },
        };

        [Fact]
        public void Rounded_Square_Has_Eight_Points_With_Convex_Bulges()
        {
            DeployPolyline box = DeployMarkupRules.Rounded(Square(1000), 100);

            Assert.True(box.Closed);
            Assert.Equal(8, box.Points.Count);
            Assert.Equal(4, box.Bulges.Count(b => Math.Abs(b - Math.Tan(Math.PI / 8)) < 1e-9));
            Assert.True(box.Points[0].DistanceTo(new Vector2(0, 100)) < 1e-9); // tiếp điểm trên cạnh trước đỉnh (0,0)
            Assert.True(box.Points[1].DistanceTo(new Vector2(100, 0)) < 1e-9);
        }

        [Fact]
        public void Rounded_Concave_Corner_Has_Negative_Bulge_And_Radius_Zero_Keeps_Corners()
        {
            DeployPolyline box = DeployMarkupRules.Rounded(LShape(), 300);
            Assert.Equal(12, box.Points.Count);
            Assert.Single(box.Bulges, b => b < 0); // góc lõm (3000, 2000)

            DeployPolyline sharp = DeployMarkupRules.Rounded(LShape(), 0);
            Assert.Equal(6, sharp.Points.Count);
            Assert.All(sharp.Bulges, b => Assert.Equal(0, b));
        }

        [Fact]
        public void Rounded_Radius_Shrinks_On_Short_Edges()
        {
            DeployPolyline box = DeployMarkupRules.Rounded(Square(400), 1000);

            // Tiếp tuyến không vượt nửa cạnh (200) → hai cung chạm nhau giữa cạnh, không chồng.
            Assert.All(box.Points, p => Assert.True(p.X >= -1e-9 && p.X <= 400 + 1e-9 && p.Y >= -1e-9 && p.Y <= 400 + 1e-9));
            Assert.True(box.Points[0].DistanceTo(new Vector2(0, 200)) < 1e-9);
        }

        [Fact]
        public void Build_Box_Follows_Room_Shape_Outside_Walls()
        {
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(Input(LShape()), new DeployMarkup { Radius = 0 });

            DeployPolyline box = drawing.View.Polylines.Single();
            Assert.Equal(DeployStroke.Frame, box.Kind);
            Assert.Equal(6, box.Points.Count); // chữ L ra chữ L, không ra chữ nhật
            // Cách thông thủy = tường 200 + 300.
            Assert.Contains(box.Points, p => p.DistanceTo(new Vector2(-500, -500)) < 1e-6);
            Assert.Contains(box.Points, p => p.DistanceTo(new Vector2(3500, 2500)) < 1e-6); // góc lõm dời ra ngoài
        }

        [Fact]
        public void Build_Clockwise_Room_Still_Offsets_Outward()
        {
            List<Vector2> clockwise = Square(3000);
            clockwise.Reverse();

            DeployPolyline box = DeployMarkupRules.Build(Input(clockwise), new DeployMarkup { Radius = 0 }).View.Polylines.Single();

            Assert.Equal(-500, box.Points.Min(p => p.X), 6);
            Assert.Equal(3500, box.Points.Max(p => p.X), 6);
        }

        [Fact]
        public void Build_Elevation_Symbol_Avoids_Tag_And_Lists_Enabled_Names()
        {
            DeployMarkupInput input = Input(Square(3000));
            var markup = new DeployMarkup();
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, markup);

            DeploySymbol elev = drawing.View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Elevation);
            Assert.Equal(new[] { "A", "B", "C", "D" }, elev.Attributes.Select(a => a.Value));
            Assert.StartsWith("TPA_TK_HUONG_", elev.BlockName);
            Assert.True(elev.At.Y < input.TagAt.Y - 200); // dưới tag, không đè
            Assert.Equal(elev.At, markup.Elev);
            Assert.True(markup.Drawn);
        }

        [Fact]
        public void Build_No_Elevation_Symbol_When_No_Section_Enabled()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.Elevations.Clear();

            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, new DeployMarkup());

            Assert.DoesNotContain(drawing.View.Symbols, s => s.Kind == DeploySymbolKinds.Elevation);
            Assert.False(drawing.HasElev);
        }

        [Fact]
        public void Build_Callout_Outside_Box_With_Leader_Ending_On_Box()
        {
            var markup = new DeployMarkup { Number = 3, Radius = 0 };
            DeployMarkupInput input = Input(Square(3000));
            input.AutoSheet = "KT-08";
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, markup);

            DeploySymbol callout = drawing.View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Callout);
            Assert.Equal("03", callout.Attributes.Single(a => a.Tag == DeployMarkupRules.DetailTag).Value);
            Assert.Equal("KT-08", callout.Attributes.Single(a => a.Tag == DeployMarkupRules.SheetTag).Value);
            Assert.True(callout.At.X > 3500 && callout.At.Y > 3500); // ngoài góc trên phải

            List<Segment2> leader = drawing.View.Lines.Select(l => l.Line).ToList();
            Assert.Equal(2, leader.Count);
            Vector2 end = leader[1].End;
            List<Vector2> box = drawing.View.Polylines.Single().Points;
            Assert.Contains(Polyline2.Segments(box, true), s => s.DistanceTo(end) < 1e-6);
            Assert.Equal("03", markup.LastDetail);
            Assert.Equal("KT-08", markup.LastSheet);
        }

        [Fact]
        public void Build_Callout_Tries_Next_Corner_When_Blocked()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.Obstacles.Add(new[] { new Vector2(3400, 3400), new Vector2(6000, 3400), new Vector2(6000, 6000), new Vector2(3400, 6000) });

            DeploySymbol callout = DeployMarkupRules.Build(input, new DeployMarkup()).View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Callout);

            Assert.True(callout.At.X < -500 && callout.At.Y > 3500); // góc trên trái
        }

        [Fact]
        public void Sheet_Without_Frame_Shows_Dash_And_Hand_Edits_Win()
        {
            var markup = new DeployMarkup { Number = 1 };
            Assert.Equal("—", DeployMarkupRules.SheetOf(markup, ""));
            Assert.Equal("01", DeployMarkupRules.DetailOf(markup));

            markup.SheetText = "NT-02";
            markup.DetailText = "5a";
            Assert.Equal("NT-02", DeployMarkupRules.SheetOf(markup, "KT-08"));
            Assert.Equal("5a", DeployMarkupRules.DetailOf(markup));
        }

        [Fact]
        public void Adopt_Moved_Symbols_And_Edited_Text_Are_Kept_On_Rebuild()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.AutoSheet = "KT-08";
            var markup = new DeployMarkup { Number = 1 };
            DeployMarkupDrawing first = DeployMarkupRules.Build(input, markup);

            // Chưa đổi gì → không nhận.
            Assert.False(DeployMarkupRules.AdoptElevation(markup, first.Elev));
            Assert.False(DeployMarkupRules.AdoptCallout(markup, first.Callout, "01", "KT-08"));

            // Người dùng dời hai ký hiệu + sửa số chi tiết.
            var movedElev = new Vector2(500, 2500);
            var movedCallout = new Vector2(-2000, -2000);
            Assert.True(DeployMarkupRules.AdoptElevation(markup, movedElev));
            Assert.True(DeployMarkupRules.AdoptCallout(markup, movedCallout, "7", "KT-08"));

            input.AutoSheet = "KT-09"; // đánh số lại bộ bản vẽ
            DeployMarkupDrawing second = DeployMarkupRules.Build(input, markup);

            Assert.Equal(movedElev, second.Elev);
            Assert.Equal(movedCallout, second.Callout);
            Assert.Equal("7", second.Detail);
            Assert.Equal("KT-09", second.Sheet); // số bản vẽ chưa sửa tay → theo khung mới
            Assert.Equal(2, second.View.Lines.Count); // leader nối lại tới chỗ mới
            Assert.True(second.View.Lines[0].Line.Start.X < -1000);
        }

        [Fact]
        public void Adopt_Before_First_Draw_Does_Nothing()
        {
            var markup = new DeployMarkup();
            Assert.False(DeployMarkupRules.AdoptElevation(markup, new Vector2(10, 10)));
            Assert.False(DeployMarkupRules.AdoptCallout(markup, new Vector2(10, 10), "9", "X"));
            Assert.False(markup.CalloutPinned);
        }

        [Fact]
        public void Next_Number_Is_Max_Plus_One()
        {
            Assert.Equal(1, DeployMarkupRules.NextNumber(Array.Empty<int>()));
            Assert.Equal(4, DeployMarkupRules.NextNumber(new[] { 1, 3, 0 }));
        }

        [Fact]
        public void Markup_Survives_Json_And_Old_Deploy_Gets_Default()
        {
            var deploy = new RoomDeploy();
            deploy.Markup.Number = 2;
            deploy.Markup.CalloutPinned = true;
            deploy.Markup.CalloutX = 123;
            deploy.Markup.SheetText = "KT-01";

            RoomDeploy back = JsonCodec.Deserialize<RoomDeploy>(JsonCodec.Serialize(deploy));
            Assert.Equal(2, back.Markup.Number);
            Assert.True(back.Markup.CalloutPinned);
            Assert.Equal(123, back.Markup.CalloutX);
            Assert.Equal("KT-01", back.Markup.SheetText);
            Assert.NotSame(deploy.Markup, deploy.Clone().Markup);

            // Bộ trước 08/11 không có "markup" → mặc định bật, cách 300, bo 300.
            RoomDeploy old = JsonCodec.Deserialize<RoomDeploy>("{\"id\":\"x\",\"roomId\":\"r\",\"scale\":50}");
            Assert.True(old.Markup.Enabled);
            Assert.Equal(DeployMarkup.DefaultOffset, old.Markup.Offset);
            Assert.Equal(DeployMarkup.DefaultRadius, old.Markup.Radius);
            Assert.False(old.Markup.Drawn);
        }

        [Fact]
        public void Edited_Elevation_Letters_Rename_Sections_But_Not_To_Duplicates()
        {
            var elevations = new List<RoomDeployElevation>
            {
                new RoomDeployElevation { Name = "A", Enabled = true },
                new RoomDeployElevation { Name = "B", Enabled = false }, // tắt → không có trên ký hiệu
                new RoomDeployElevation { Name = "C", Enabled = true },
            };
            Assert.Equal(new[] { "A", "C" }, DeployMarkupRules.Shown(elevations).Select(e => e.Name));

            Assert.False(DeployMarkupRules.AdoptElevationNames(elevations, new[] { "A", "C" }));
            Assert.True(DeployMarkupRules.AdoptElevationNames(elevations, new[] { "A1", "c" }));
            Assert.Equal("A1", elevations[0].Name);
            Assert.Equal("c", elevations[2].Name);

            // Trùng tên mặt cắt khác (kể cả đang tắt) hoặc trống → bỏ qua.
            Assert.False(DeployMarkupRules.AdoptElevationNames(elevations, new[] { "B", " " }));
            Assert.Equal("A1", elevations[0].Name);
            Assert.Equal("c", elevations[2].Name);
        }

        [Fact]
        public void Reset_Edits_Returns_Symbols_To_Auto()
        {
            var markup = new DeployMarkup { ElevPinned = true, CalloutPinned = true, DetailText = "7", SheetText = "X", Number = 2 };

            DeployMarkupRules.ResetEdits(markup);

            Assert.False(markup.ElevPinned);
            Assert.False(markup.CalloutPinned);
            Assert.Equal("02", DeployMarkupRules.DetailOf(markup));
            Assert.Equal("KT-01", DeployMarkupRules.SheetOf(markup, "KT-01"));
        }

        [Fact]
        public void Elevation_Symbol_Avoids_Furniture_Below_Tag()
        {
            // Ảnh 08/11: ký hiệu đè lên giường ngay dưới tag.
            DeployMarkupInput input = Input(Square(4000));
            input.TagAt = new Vector2(2000, 2600);
            var bed = new[] { new Vector2(800, 200), new Vector2(3200, 200), new Vector2(3200, 2000), new Vector2(800, 2000) };
            input.Obstacles.Add(bed);

            DeploySymbol elev = DeployMarkupRules.Build(input, new DeployMarkup()).View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Elevation);
            (Vector2 min, Vector2 max) = elev.LocalBounds();

            bool overlaps = elev.At.X + min.X < 3200 && elev.At.X + max.X > 800 && elev.At.Y + min.Y < 2000 && elev.At.Y + max.Y > 200;
            Assert.False(overlaps, $"Ký hiệu tại {elev.At} đè giường");
        }
    }
}
