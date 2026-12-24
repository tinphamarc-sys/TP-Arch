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

        [Fact]
        public void Drawing_Elevation_Fields_Default_From_Old_Data_And_Clone_Deeply()
        {
            // Dữ liệu trước 24/11 không có các trường ký hiệu trích đoạn → đồng bộ (không riêng), danh sách ô rỗng.
            DeployMarkup old = JsonCodec.Deserialize<DeployMarkup>("{\"enabled\":true,\"elevSymbol\":\"MY_ELEV\"}");
            Assert.False(old.DrawingElevOwn);
            Assert.Equal(string.Empty, old.DrawingElevSymbol);
            Assert.Empty(old.DrawingSlots);

            var markup = new DeployMarkup { DrawingElevOwn = true, DrawingElevSymbol = "OWN" };
            markup.DrawingSlots.AddRange(new[] { "A", "B", string.Empty, "D" });
            DeployMarkup copy = markup.Clone();
            copy.DrawingSlots[0] = "A1";
            Assert.Equal("A", markup.DrawingSlots[0]); // sao chép sâu

            DeployMarkup back = JsonCodec.Deserialize<DeployMarkup>(JsonCodec.Serialize(markup));
            Assert.True(back.DrawingElevOwn);
            Assert.Equal("OWN", back.DrawingElevSymbol);
            Assert.Equal(new[] { "A", "B", string.Empty, "D" }, back.DrawingSlots);
        }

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
            ElevSlots = new[] { "A", "B", "C", "D" },
            Scale = 50,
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
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(Input(LShape()), new DeployMarkup { RadiusPaper = 0 });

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

            DeployPolyline box = DeployMarkupRules.Build(Input(clockwise), new DeployMarkup { RadiusPaper = 0 }).View.Polylines.Single();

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
            input.ElevSlots = new[] { "", "", "", "" };

            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, new DeployMarkup());

            Assert.DoesNotContain(drawing.View.Symbols, s => s.Kind == DeploySymbolKinds.Elevation);
            Assert.False(drawing.HasElev);
        }

        [Fact]
        public void Build_Callout_Outside_Box_With_Leader_Ending_On_Box()
        {
            var markup = new DeployMarkup { Number = 3, RadiusPaper = 0 };
            DeployMarkupInput input = Input(Square(3000));
            input.AutoSheet = "KT-08";
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, markup);

            DeploySymbol callout = drawing.View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Callout);
            Assert.Equal("03", callout.Attributes.Single(a => a.Tag == DeployMarkupRules.DetailTag).Value);
            Assert.Equal("KT-08", callout.Attributes.Single(a => a.Tag == DeployMarkupRules.SheetTag).Value);
            Assert.True(callout.At.X > 3500 && callout.At.Y > 3500); // ngoài góc trên phải

            DeployLeader leader = drawing.View.Leaders.Single();
            Assert.Equal(3, leader.Points.Count); // chấm → khuỷu → mép vòng
            Assert.Equal(DeployMarkupRules.LeaderDotPaper, leader.ArrowPaper);
            Assert.Equal(DeployMarkupRules.CalloutId, leader.Source.Id);
            List<Vector2> box = drawing.View.Polylines.Single().Points;
            Assert.Contains(Polyline2.Segments(box, true), s => s.DistanceTo(leader.Points[0]) < 1e-6); // chấm nằm trên nét đứt
            Assert.Equal(DeployMarkupRules.CalloutRadius * 50, leader.Points[2].DistanceTo(callout.At), 6); // chạm vòng trong (Ø800 ở 1/100)
            Assert.Empty(drawing.View.Lines);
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
            DeployLeader leader = second.View.Leaders.Single(); // leader nối lại tới chỗ mới
            Assert.True(leader.Points[leader.Points.Count - 1].X < -1000);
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
            Assert.Equal(DeployMarkup.DefaultOffsetPaper, old.Markup.OffsetPaper);
            Assert.Equal(DeployMarkup.DefaultRadiusPaper, old.Markup.RadiusPaper);
            Assert.False(old.Markup.Drawn);
        }

        [Fact]
        public void Elevations_Go_To_Slots_By_Look_Direction_And_Off_Ones_Are_Blank()
        {
            var elevations = new List<RoomDeployElevation>
            {
                new RoomDeployElevation { Name = "A", Enabled = true, LookAngle = Math.PI / 2 },
                new RoomDeployElevation { Name = "B", Enabled = true, LookAngle = 0 },
                new RoomDeployElevation { Name = "C", Enabled = false, LookAngle = -Math.PI / 2 }, // tắt → ô dưới trống
                new RoomDeployElevation { Name = "D", Enabled = true, LookAngle = Math.PI },
            };

            RoomDeployElevation?[] slots = DeployMarkupRules.Slots(elevations, 0, 0);
            Assert.Equal(new[] { "A", "B", "", "D" }, DeployMarkupRules.SlotTexts(slots));

            // Phòng xoay 30° (lưới xoay): hướng nhìn + phương phòng cùng xoay → vẫn đúng ô.
            double turn = Math.PI / 6;
            Assert.Equal(new[] { "A", "B", "", "D" }, DeployMarkupRules.SlotTexts(DeployMarkupRules.Slots(elevations, turn, turn)));
        }

        [Fact]
        public void Edited_Slot_Text_Renames_Section_But_Not_To_Duplicates()
        {
            var elevations = new List<RoomDeployElevation>
            {
                new RoomDeployElevation { Name = "A", Enabled = true, LookAngle = Math.PI / 2 },
                new RoomDeployElevation { Name = "B", Enabled = false, LookAngle = 0 },
                new RoomDeployElevation { Name = "C", Enabled = true, LookAngle = -Math.PI / 2 },
            };
            RoomDeployElevation?[] slots = DeployMarkupRules.Slots(elevations, 0, 0);

            Assert.False(DeployMarkupRules.AdoptElevationNames(slots, elevations, new[] { "A", "", "C", "" }));
            Assert.True(DeployMarkupRules.AdoptElevationNames(slots, elevations, new[] { "A1", "x", "c", "y" })); // ô tắt / ô trống: bỏ qua
            Assert.Equal("A1", elevations[0].Name);
            Assert.Equal("B", elevations[1].Name);
            Assert.Equal("c", elevations[2].Name);

            // Trùng tên mặt cắt đang bật khác hoặc xóa trắng → bỏ qua.
            Assert.False(DeployMarkupRules.AdoptElevationNames(slots, elevations, new[] { "C", null, " ", null }));
            Assert.Equal("A1", elevations[0].Name);
        }

        [Fact]
        public void Edited_Slot_Text_Can_Take_The_Name_Of_A_Hidden_Section_Or_Swap_Two_Names()
        {
            List<RoomDeployElevation> Sections() => new List<RoomDeployElevation>
            {
                new RoomDeployElevation { Name = "A", Enabled = true, LookAngle = Math.PI / 2 },
                new RoomDeployElevation { Name = "B", Enabled = false, LookAngle = 0 },
                new RoomDeployElevation { Name = "C", Enabled = true, LookAngle = -Math.PI / 2 },
                new RoomDeployElevation { Name = "D", Enabled = true, LookAngle = Math.PI },
            };

            // Tên của mặt cắt đang TẮT: lấy được, mặt cắt tắt nhận tên cũ (không để hai mặt cắt cùng tên).
            List<RoomDeployElevation> all = Sections();
            Assert.True(DeployMarkupRules.AdoptElevationNames(DeployMarkupRules.Slots(all, 0, 0), all, new[] { "b", "", "C", "D" }));
            Assert.Equal(new[] { "b", "A", "C", "D" }, all.Select(e => e.Name));

            // Đổi chỗ hai chữ cùng lúc (EATTEDIT).
            all = Sections();
            Assert.True(DeployMarkupRules.AdoptElevationNames(DeployMarkupRules.Slots(all, 0, 0), all, new[] { "C", "", "A", "D" }));
            Assert.Equal(new[] { "C", "B", "A", "D" }, all.Select(e => e.Name));

            // Chuỗi đổi vướng một mặt cắt không đổi: A → C, C → D (D đứng yên) → không chữ nào đổi được.
            all = Sections();
            Assert.False(DeployMarkupRules.AdoptElevationNames(DeployMarkupRules.Slots(all, 0, 0), all, new[] { "C", "", "D", "D" }));
            Assert.Equal(new[] { "A", "B", "C", "D" }, all.Select(e => e.Name));

            // Hai ô gõ cùng một tên mới → ô trước được, ô sau giữ.
            all = Sections();
            Assert.True(DeployMarkupRules.AdoptElevationNames(DeployMarkupRules.Slots(all, 0, 0), all, new[] { "X", "", "x", "D" }));
            Assert.Equal(new[] { "X", "B", "C", "D" }, all.Select(e => e.Name));
        }

        [Fact]
        public void Diamond_Symbol_Has_Four_Slot_Attributes_Hatch_And_Rotation()
        {
            DeploySymbol symbol = DeployMarkupRules.ElevationSymbol(new Vector2(10, 20), new[] { "1", "2", "", "4" }, 100, 0.3);

            Assert.Equal(new[] { "HUONG1", "HUONG2", "HUONG3", "HUONG4" }, symbol.Attributes.Select(a => a.Tag));
            Assert.Equal(new[] { "1", "2", "", "4" }, symbol.Attributes.Select(a => a.Value));
            Assert.True(symbol.Attributes[0].Position.Y > 0 && symbol.Attributes[1].Position.X > 0); // 1 trên, 2 phải
            Assert.Equal(6, symbol.Lines.Count); // 4 cạnh thoi + 2 đường chéo
            Assert.Single(symbol.Circles);
            Assert.Equal(3.5, symbol.Circles[0].Radius); // Block 1:1: R = 3.5 (D = 7) -> nhân Scale=100 ra D=700
            Assert.Equal(2, symbol.Attributes[0].Height); // Block 1:1: chữ cao 2 -> nhân Scale=100 ra chữ 200
            Assert.Equal(100, symbol.Scale); // Tỷ lệ 1/100 -> Scale X/Y/Z = 100
            Assert.True(new Vector2(0, 1.05).DistanceTo(symbol.Attributes[0].Position) < 1e-9);
            Assert.True(new Vector2(2.1, -1.0).DistanceTo(symbol.Attributes[1].Position) < 1e-9);
            Assert.True(new Vector2(0, -3.05).DistanceTo(symbol.Attributes[2].Position) < 1e-9);
            Assert.True(new Vector2(-2.1, -1.0).DistanceTo(symbol.Attributes[3].Position) < 1e-9);
            Assert.True(Math.Abs((DeployMarkupRules.DiamondHalf(100) / 100) - (3.5 * Math.Sqrt(2))) < 1e-9);
            Assert.Equal(0.8, symbol.Attributes[0].WidthFactor); // Width factor: 0.8
            Assert.True(symbol.Attributes[0].UseCenterJustification); // Justification: Center
            Assert.Equal("Arial", symbol.Attributes[0].TextStyle); // Text Style: Arial
            Assert.Equal(2, symbol.HatchLoops.Count); // thoi + đảo tròn
            Assert.Equal(0.3, symbol.Rotation);
            Assert.StartsWith("TPA_TK_HUONG_", symbol.BlockName);

            // Tắt / bật mặt cắt hoặc đổi tỷ lệ: cùng một định nghĩa block chuẩn 1:1.
            Assert.Equal(symbol.BlockName, DeployMarkupRules.ElevationSymbol(Vector2.Zero, new[] { "A", "B", "C", "D" }, 50, 0).BlockName);
        }

        [Fact]
        public void Callout_Symbol_Is_Paper_Block_Scaled_By_Drawing_Scale()
        {
            DeploySymbol symbol = DeployMarkupRules.CalloutSymbol(new Vector2(10, 20), "CT1", "KT.01.01", 100, "CHI TIẾT PHÒNG P2", -1);

            Assert.Equal(100, symbol.Scale); // 1/100 → Scale X/Y/Z = 100
            Assert.Equal(new[] { 4.0, 4.5 }, symbol.Circles.Select(c => c.Radius)); // Ø800 + Ø900, cùng layer ký hiệu (ByBlock)
            Assert.Equal(new Vector2(-4, 0), symbol.Lines.Single().Start); // vạch ngang chia đôi
            Assert.Equal(new Vector2(4, 0), symbol.Lines.Single().End);
            Assert.Equal(new[] { DeployMarkupRules.DetailTag, DeployMarkupRules.SheetTag, DeployMarkupRules.TitleTag }, symbol.Attributes.Select(a => a.Tag));
            Assert.Equal(new[] { "CT1", "KT.01.01", "CHI TIẾT PHÒNG P2" }, symbol.Attributes.Select(a => a.Value));
            Assert.Equal(new[] { 2.0, 1.5, 2.0 }, symbol.Attributes.Select(a => a.Height)); // 200 / 150 / 200 ở 1/100
            Assert.All(symbol.Attributes, a =>
            {
                Assert.Equal(0.8, a.WidthFactor);
                Assert.Equal("Arial", a.TextStyle);
            });
            Assert.True(symbol.Attributes[0].UseCenterJustification && symbol.Attributes[1].UseCenterJustification);
            Assert.True(new Vector2(0, 0.5).DistanceTo(symbol.Attributes[0].Position) < 1e-9); // chân chữ trên cách vạch 0,5
            Assert.True(new Vector2(0, -2.0).DistanceTo(symbol.Attributes[1].Position) < 1e-9); // đỉnh chữ dưới (cao 1,5) cách vạch 0,5

            DeployAttribute title = symbol.Attributes[2];
            Assert.False(title.Centered);
            Assert.True(title.RightAligned); // bên trái vòng: căn phải sát vòng ngoài
            Assert.True(new Vector2(-5.5, 0.5).DistanceTo(title.Position) < 1e-9);
            DeployAttribute right = DeployMarkupRules.CalloutSymbol(Vector2.Zero, "1", "2", 100, "X", 1).Attributes[2];
            Assert.False(right.RightAligned);
            Assert.True(new Vector2(5.5, 0.5).DistanceTo(right.Position) < 1e-9);

            Assert.StartsWith("TPA_TK_TRICH_", symbol.BlockName);
            Assert.Equal(symbol.BlockName, DeployMarkupRules.CalloutSymbol(Vector2.Zero, "02", "—", 50, "", -1).BlockName); // mọi tỷ lệ / chữ: một định nghĩa
            Assert.Equal(450, symbol.ScaledBounds().Max.Y, 6); // vòng ngoài R 4,5 × 100
        }

        [Fact]
        public void Old_Tool_Symbol_Blocks_Are_Outdated_But_Custom_Blocks_Are_Not()
        {
            string callout = DeployMarkupRules.CalloutSymbol(Vector2.Zero, "1", "2", 50).BlockName;
            string elev = DeployMarkupRules.ElevationSymbol(Vector2.Zero, new[] { "A", "", "", "" }, 50, 0).BlockName;

            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.CalloutId, callout));
            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.CalloutId, DeployMarkupRules.CalloutSymbol(Vector2.Zero, "1", "2", 50, "A", 1).BlockName)); // bản tên bên phải
            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.ElevId, elev));
            Assert.True(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.CalloutId, "TPA_TK_TRICH_0badc0de")); // mẫu trước 10/11
            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.CalloutId, "KH_TRICH")); // block tự vẽ
            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.BoxId, "TPA_TK_TRICH_0badc0de"));
            Assert.False(DeployMarkupRules.IsOutdatedBlock(DeployMarkupRules.CalloutId, null));
        }

        [Fact]
        public void Leader_Dot_Lies_On_Rounded_Box_Not_Sharp_Corner()
        {
            DeployMarkupInput input = Input(Square(3000));
            var markup = new DeployMarkup { RadiusPaper = 6 }; // bo R300 ở 1:50
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, markup);

            Vector2 dot = drawing.View.Leaders.Single().Points[0];
            // Góc nhọn (3500, 3500) nằm NGOÀI cung bo; chấm phải nằm trên cung: cách tâm cung (3200, 3200) đúng R300.
            Assert.True(dot.DistanceTo(new Vector2(3500, 3500)) > 50);
            Assert.Equal(300, dot.DistanceTo(new Vector2(3200, 3200)), 0);
        }

        [Fact]
        public void Title_Lengthens_Shoulder_And_Edits_Are_Kept()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.AutoTitle = DeployMarkupRules.AutoTitle("PHÒNG NGỦ P2");
            var markup = new DeployMarkup { Number = 1 };
            DeployMarkupDrawing drawing = DeployMarkupRules.Build(input, markup);

            Assert.Equal("CHI TIẾT PHÒNG NGỦ P2", drawing.Title);
            DeploySymbol callout = drawing.View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Callout);
            Assert.Equal("CHI TIẾT PHÒNG NGỦ P2", callout.Value(DeployMarkupRules.TitleTag));
            List<Vector2> leader = drawing.View.Leaders.Single().Points;
            Vector2 start = leader[leader.Count - 1];
            Vector2 elbow = leader[leader.Count - 2];
            Assert.Equal(DeployMarkupRules.ShoulderPaper(drawing.Title) * 50, start.DistanceTo(elbow), 6); // vai ngang dài theo chữ
            Assert.True(DeployMarkupRules.ShoulderPaper(drawing.Title) > DeployMarkupRules.ShoulderPaper(""));
            Assert.Equal(DeployMarkupRules.CalloutRadius, DeployMarkupRules.ShoulderPaper(" "));

            // Sửa chữ tên (EATTEDIT) → giữ khi vẽ lại; "Vẽ lại cả nét sửa tay" → về tự.
            Assert.False(DeployMarkupRules.AdoptCallout(markup, drawing.Callout, null, null, "CHI TIẾT PHÒNG NGỦ P2"));
            Assert.True(DeployMarkupRules.AdoptCallout(markup, drawing.Callout, null, null, "CHI TIẾT WC"));
            Assert.Equal("CHI TIẾT WC", DeployMarkupRules.Build(input, markup).Title);
            DeployMarkupRules.ResetEdits(markup);
            Assert.Equal("CHI TIẾT PHÒNG NGỦ P2", DeployMarkupRules.Build(input, markup).Title);
            Assert.Equal(string.Empty, DeployMarkupRules.AutoTitle(" "));
        }

        [Fact]
        public void Flatten_Keeps_Corners_And_Splits_Arcs_In_Order()
        {
            DeployPolyline box = DeployMarkupRules.Rounded(Square(1000), 100);
            List<Vector2> path = DeployMarkupRules.Flatten(box, 1);

            Assert.True(path.Count > box.Points.Count);
            Assert.All(path, p => Assert.True(p.X >= -1e-6 && p.X <= 1000 + 1e-6 && p.Y >= -1e-6 && p.Y <= 1000 + 1e-6));
            Assert.All(Polyline2.Segments(path, true), s => Assert.True(s.Vector.Length < 800 + 1e-6)); // đúng thứ tự: không đoạn nào nhảy chéo
            foreach (Vector2 corner in Square(1000))
            {
                Assert.DoesNotContain(path, p => p.DistanceTo(corner) < 40); // góc nhọn không còn — điểm giữa cung cách góc 41,4
            }
        }

        [Fact]
        public void Slot_At_Cursor_Follows_Direction_From_Symbol_Center_And_Rotation()
        {
            var c = new Vector2(1000, 2000);
            Assert.Equal(0, DeployMarkupRules.SlotAt(c, 0, c + new Vector2(10, 200))); // trên
            Assert.Equal(1, DeployMarkupRules.SlotAt(c, 0, c + new Vector2(200, -10))); // phải
            Assert.Equal(2, DeployMarkupRules.SlotAt(c, 0, c + new Vector2(0, -5))); // dưới
            Assert.Equal(3, DeployMarkupRules.SlotAt(c, 0, c + new Vector2(-300, 40))); // trái
            Assert.Equal(-1, DeployMarkupRules.SlotAt(c, 0, c)); // đúng tâm

            // Ký hiệu xoay 90° (phòng xoay): ô "trên" của ký hiệu nằm phía trái thật.
            Assert.Equal(0, DeployMarkupRules.SlotAt(c, Math.PI / 2, c + new Vector2(-200, 0)));
            Assert.Equal(1, DeployMarkupRules.SlotAt(c, Math.PI / 2, c + new Vector2(0, 200)));
        }

        [Fact]
        public void Sheet_Target_Follows_Hand_Edited_Number_Then_Own_Sheet()
        {
            var frames = new List<(long, string)> { (11, "BV-12"), (22, "bv-13 "), (0, "BV-14") };
            var markup = new DeployMarkup();

            Assert.Equal(5, DeployMarkupRules.SheetTarget(markup, 5, frames)); // số tự → khung của bộ
            markup.SheetText = "BV-13";
            Assert.Equal(22, DeployMarkupRules.SheetTarget(markup, 5, frames)); // số sửa tay → khung số đó
            markup.SheetText = "BV-99";
            Assert.Equal(5, DeployMarkupRules.SheetTarget(markup, 5, frames)); // không có khung số đó → khung của bộ
            markup.SheetText = "BV-14";
            Assert.Equal(0, DeployMarkupRules.SheetTarget(markup, 0, frames)); // chưa đặt khung
        }

        [Fact]
        public void Leader_Points_Start_On_Box_And_Skip_Elbow_On_Box()
        {
            List<Vector2> box = Square(1000);

            List<Vector2> bent = DeployMarkupRules.LeaderPoints(new Vector2(1500, 1300), 100, box);
            Assert.Equal(3, bent.Count);
            Assert.True(bent[0].DistanceTo(new Vector2(1000, 1000)) < 1e-9); // góc gần khuỷu nhất
            Assert.True(bent[1].DistanceTo(new Vector2(1300, 1300)) < 1e-9);
            Assert.True(bent[2].DistanceTo(new Vector2(1400, 1300)) < 1e-9);

            List<Vector2> straight = DeployMarkupRules.LeaderPoints(new Vector2(1200, 500), 100, box);
            Assert.Equal(2, straight.Count); // khuỷu nằm trên nét đứt → một đoạn thẳng
            Assert.True(straight[0].DistanceTo(new Vector2(1000, 500)) < 1e-9);

            Assert.Empty(DeployMarkupRules.LeaderPoints(Vector2.Zero, 100, new List<Vector2>()));
        }

        [Fact]
        public void Box_Uses_Paper_Units_Times_Scale_And_Can_Be_Hidden()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.Scale = 100;
            var markup = new DeployMarkup { OffsetPaper = 5, RadiusPaper = 0 };

            DeployPolyline box = DeployMarkupRules.Build(input, markup).View.Polylines.Single();
            Assert.Equal(-700, box.Points.Min(p => p.X), 6); // tường 200 + 5 mm × 100

            markup.BoxHidden = true;
            DeployMarkupDrawing hidden = DeployMarkupRules.Build(input, markup);
            Assert.Empty(hidden.View.Polylines);
            Assert.NotEmpty(hidden.View.Leaders); // leader vẫn có
        }

        [Fact]
        public void Style_Applies_To_All_But_Custom_Keeps_Its_Box()
        {
            var style = new DeployMarkupStyle { OffsetPaper = 8, RadiusPaper = 2, ElevSymbol = "KH_HUONG", CalloutSymbol = "KH_TRICH" };
            style.Line.WidthPaper = 0.35;
            style.Line.Linetype = "HIDDEN";
            var shared = new DeployMarkup();
            var custom = new DeployMarkup { Custom = true, OffsetPaper = 3 };

            DeployMarkupRules.ApplyStyle(shared, style);
            DeployMarkupRules.ApplyStyle(custom, style);

            Assert.Equal(8, shared.OffsetPaper);
            Assert.Equal(0.35, shared.Line.WidthPaper);
            Assert.Equal("HIDDEN", shared.Line.Linetype);
            Assert.NotSame(style.Line, shared.Line); // bản sao — sửa riêng sau này không đổi kiểu chung
            Assert.Equal(3, custom.OffsetPaper);
            Assert.Equal(DeployLineStyle.DefaultWidthPaper, custom.Line.WidthPaper);
            Assert.Equal("KH_HUONG", custom.ElevSymbol); // mẫu ký hiệu luôn theo kiểu chung
            Assert.Equal("KH_TRICH", DeployMarkupRules.StyleOf(shared).CalloutSymbol);
            Assert.Equal("HIDDEN", DeployMarkupRules.StyleOf(shared).Line.Linetype);
        }

        [Fact]
        public void Style_Never_Hides_Or_Shows_Box_Hide_Is_Per_Room()
        {
            var hidden = new DeployMarkup { BoxHidden = true };
            var shown = new DeployMarkup();

            DeployMarkupRules.ApplyStyle(hidden, new DeployMarkupStyle());
            DeployMarkupRules.ApplyStyle(shown, new DeployMarkupStyle());

            Assert.True(hidden.BoxHidden);
            Assert.False(shown.BoxHidden);
        }

        [Fact]
        public void Old_Data_Hidden_By_Shared_Style_Shows_Again_Custom_Hide_Kept()
        {
            // Trước V4b: "Ẩn nét đứt" là kiểu chung → bộ không đặt riêng bị ẩn (lỗi 09/11: phòng mới không có nét đứt, không bấm được để hiện lại).
            DeployMarkup shared = JsonCodec.Deserialize<DeployMarkup>("{\"boxHidden\":true,\"custom\":false}");
            DeployMarkup custom = JsonCodec.Deserialize<DeployMarkup>("{\"boxHidden\":true,\"custom\":true}");
            DeployMarkup current = JsonCodec.Deserialize<DeployMarkup>(JsonCodec.Serialize(new DeployMarkup { BoxHidden = true }));

            Assert.False(shared.BoxHidden);
            Assert.True(custom.BoxHidden);
            Assert.True(current.BoxHidden); // ẩn riêng bằng con mắt (dữ liệu mới) giữ nguyên
            Assert.True(shared.HideLocal);
            Assert.Equal(DeployLineStyle.DefaultWidthPaper, shared.Line.WidthPaper); // dữ liệu cũ nhận nét mặc định
        }

        [Fact]
        public void Old_Shared_Style_With_BoxHidden_Is_Ignored()
        {
            DeployMarkupStyle style = JsonCodec.Deserialize<DeployMarkupStyle>("{\"offsetPaper\":6,\"radiusPaper\":6,\"boxHidden\":true}");
            var markup = new DeployMarkup();

            DeployMarkupRules.ApplyStyle(markup, style);

            Assert.False(markup.BoxHidden);
            Assert.Equal(DeployLineStyle.DefaultWidthPaper, style.Line.WidthPaper);
        }

        [Fact]
        public void Box_Carries_Width_In_Paper_Times_Scale_And_Line_Style()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.Scale = 50;
            var markup = new DeployMarkup();
            markup.Line.Linetype = "DASHED2";
            markup.Line.Layer = "A_Symbol";
            markup.Line.Color = 3;
            markup.Line.LinetypeScale = 12;

            DeployPolyline box = DeployMarkupRules.Build(input, markup).View.Polylines.Single();

            Assert.Equal(12.5, box.Width, 6); // 0,25 mm giấy × 50
            Assert.NotNull(box.Line);
            Assert.Equal("DASHED2", box.Line!.Linetype);
            Assert.Equal("A_Symbol", box.Line.Layer);
            Assert.Equal(3, box.Line.Color);
            Assert.Equal(12, box.Line.LinetypeScale);
        }

        [Fact]
        public void Line_Style_Normalizes_Bad_Values()
        {
            DeployLineStyle line = JsonCodec.Deserialize<DeployLineStyle>("{\"widthPaper\":-1,\"linetype\":\" HIDDEN \",\"linetypeScale\":-5,\"layer\":null,\"color\":999}");

            Assert.Equal(0, line.WidthPaper);
            Assert.Equal("HIDDEN", line.Linetype);
            Assert.Equal(0, line.LinetypeScale);
            Assert.Equal(string.Empty, line.Layer);
            Assert.Equal(DeployLineStyle.ByLayer, line.Color);
            Assert.Equal(0, new DeployLineStyle { WidthPaper = 0 }.Width(100));
            Assert.Equal(25, new DeployLineStyle().Width(100), 6);
        }

        [Fact]
        public void Renumber_Follows_Creation_Order_And_Clears_Hand_Edits()
        {
            var a = new DeployMarkup { Number = 5 };
            var b = new DeployMarkup { Number = 2, DetailText = "7a" };
            var c = new DeployMarkup { Number = 0 };

            DeployMarkupRules.Renumber(new[] { a, b, c });

            Assert.Equal(1, b.Number);
            Assert.Equal(2, a.Number);
            Assert.Equal(3, c.Number);
            Assert.Equal("01", DeployMarkupRules.DetailOf(b));
        }

        [Fact]
        public void Custom_Elevation_Block_Is_Inserted_With_Mapped_Tags_And_Scaled()
        {
            DeployMarkupInput input = Input(Square(3000));
            input.Scale = 100;
            input.ElevItem = new DeploySymbolItem { Kind = DeploySymbolKinds.Elevation, Block = "KH_HUONG", Tags = { "T", "R", "B", "L" }, CaptureScale = 50, Radius = 300 };

            DeploySymbol elev = DeployMarkupRules.Build(input, new DeployMarkup()).View.Symbols.Single(s => s.Kind == DeploySymbolKinds.Elevation);

            Assert.Equal("KH_HUONG", elev.CustomBlock);
            Assert.Equal(2, elev.CustomScale); // vẽ ở 1:50, dùng ở 1:100
            Assert.Equal(new[] { "T", "R", "B", "L" }, elev.Attributes.Select(a => a.Tag));
            Assert.Equal(new[] { "A", "B", "C", "D" }, elev.Attributes.Select(a => a.Value));
        }

        [Fact]
        public void Map_Elevation_Block_By_Attribute_Position()
        {
            // Như block người dùng gửi 08/11: tag "1".."4" ở trên / phải / dưới / trái, gốc block lệch góc.
            var attributes = new List<(string, Vector2)>
            {
                ("3", new Vector2(500, 200)), ("2", new Vector2(800, 500)), ("4", new Vector2(200, 500)), ("1", new Vector2(500, 800)),
            };

            Assert.Equal(new[] { "1", "2", "3", "4" }, DeploySymbolRules.MapElevation(attributes, out string error));
            Assert.Equal(string.Empty, error);

            Assert.Null(DeploySymbolRules.MapElevation(attributes.Take(3).ToList(), out error));
            Assert.Contains("4 thuộc tính", error);
        }

        [Fact]
        public void Map_Callout_Block_Top_Is_Detail_Bottom_Is_Sheet()
        {
            Assert.Equal(new[] { "SO", "BV" }, DeploySymbolRules.MapCallout(new List<(string, Vector2)> { ("BV", new Vector2(0, -100)), ("SO", new Vector2(0, 100)) }, out _));
            Assert.Null(DeploySymbolRules.MapCallout(new List<(string, Vector2)> { ("X", new Vector2(0, 0)) }, out string error));
            Assert.Contains("2 thuộc tính", error);
        }

        [Fact]
        public void Library_Upsert_Find_Remove_And_Json()
        {
            var data = new DeploySymbolLibraryData();
            DeploySymbolRules.Upsert(data, new DeploySymbolItem { Kind = DeploySymbolKinds.Elevation, Block = "KH", Tags = { "1", "2", "3", "4" } });
            DeploySymbolRules.Upsert(data, new DeploySymbolItem { Kind = DeploySymbolKinds.Elevation, Block = "kh", Tags = { "a", "b", "c", "d" } }); // thay

            Assert.Single(data.Items);
            Assert.Equal("a", DeploySymbolRules.Find(data, DeploySymbolKinds.Elevation, "KH")!.Tags[0]);
            Assert.Null(DeploySymbolRules.Find(data, DeploySymbolKinds.Callout, "KH"));

            DeploySymbolLibraryData back = JsonCodec.Deserialize<DeploySymbolLibraryData>(JsonCodec.Serialize(data));
            Assert.Equal("kh", back.Items.Single().Block);
            Assert.True(DeploySymbolRules.Remove(back, DeploySymbolKinds.Elevation, "KH"));
            Assert.Empty(back.Items);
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

        [Fact]
        public void Custom_Symbol_Info_Is_Copied_Into_Drawing_And_Used_Without_Library()
        {
            var library = new DeploySymbolLibraryData();
            DeploySymbolRules.Upsert(library, new DeploySymbolItem { Kind = DeploySymbolKinds.Elevation, Block = "KH", Tags = { "1", "2", "3", "4" }, Radius = 400 });
            var markup = new DeployMarkup();
            DeployMarkupRules.ApplyStyle(markup, new DeployMarkupStyle { ElevSymbol = "KH" });

            // Lần đầu: lấy từ thư viện trên máy, ghi bản sao vào bộ.
            Assert.Equal(400, DeployMarkupRules.ResolveItem(markup, DeploySymbolKinds.Elevation, library)!.Radius);
            Assert.NotNull(markup.ElevItem);

            // Máy khác / đối tác không có thư viện: vẫn dùng bản sao trong bản vẽ (JSON của bộ).
            RoomDeploy deploy = new RoomDeploy { Markup = markup };
            RoomDeploy back = JsonCodec.Deserialize<RoomDeploy>(JsonCodec.Serialize(deploy));
            Assert.Equal(new[] { "1", "2", "3", "4" }, DeployMarkupRules.ResolveItem(back.Markup, DeploySymbolKinds.Elevation, new DeploySymbolLibraryData())!.Tags);

            // Đổi về mẫu của tool → bỏ bản sao.
            DeployMarkupRules.ApplyStyle(back.Markup, new DeployMarkupStyle());
            Assert.Null(back.Markup.ElevItem);
            Assert.Null(DeployMarkupRules.ResolveItem(back.Markup, DeploySymbolKinds.Elevation, library));
        }

        [Fact]
        public void Slots_By_Name_Follow_Last_Draw_Even_When_Section_Turned_Off()
        {
            var elevations = new List<RoomDeployElevation>
            {
                new RoomDeployElevation { Name = "A", Enabled = false },
                new RoomDeployElevation { Name = "B", Enabled = true },
            };

            RoomDeployElevation?[] slots = DeployMarkupRules.SlotsByName(new[] { "A", "B", "", "X" }, elevations);

            Assert.Same(elevations[0], slots[0]);
            Assert.Same(elevations[1], slots[1]);
            Assert.Null(slots[2]);
            Assert.Null(slots[3]); // mặt cắt đã đổi tên / xóa
            Assert.Equal(new[] { "", "B", "", "" }, DeployMarkupRules.SlotTexts(slots));
        }

        /// <summary>23/12: đổi mẫu ký hiệu chỉ đổi ký hiệu đang chọn; nút "Áp cho N ký hiệu khác" mới lan.</summary>
        [Fact]
        public void Symbol_Change_Touches_Only_The_Picked_Place_Until_Spread()
        {
            var markup = new DeployMarkup { ElevSymbol = "CU" };
            Assert.True(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.ElevId, "MOI", inDrawing: false, hasDrawing: true, spread: false));
            Assert.Equal("MOI", markup.ElevSymbol);
            Assert.True(markup.DrawingElevOwn); // ký hiệu trên trích đoạn giữ mẫu đang thấy
            Assert.Equal("CU", markup.DrawingElevSymbol);

            Assert.True(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.ElevId, "RIENG", inDrawing: true, hasDrawing: true, spread: false));
            Assert.Equal("MOI", markup.ElevSymbol);
            Assert.Equal("RIENG", markup.DrawingElevSymbol);
            Assert.False(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.ElevId, "rieng", inDrawing: true, hasDrawing: true, spread: false));

            Assert.True(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.ElevId, "MOI", inDrawing: true, hasDrawing: true, spread: true));
            Assert.False(markup.DrawingElevOwn);
            Assert.Equal("MOI", markup.ElevSymbol);
            Assert.False(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.ElevId, "MOI", inDrawing: false, hasDrawing: true, spread: true));

            var noDrawing = new DeployMarkup { ElevSymbol = "CU" };
            DeployMarkupRules.SetSymbol(noDrawing, DeployMarkupRules.ElevId, "MOI", inDrawing: false, hasDrawing: false, spread: false);
            Assert.False(noDrawing.DrawingElevOwn); // chưa có trích đoạn: hình vẽ sau lấy mẫu mới

            Assert.True(DeployMarkupRules.SetSymbol(markup, DeployMarkupRules.CalloutId, "TD", inDrawing: false, hasDrawing: true, spread: false));
            Assert.Equal("TD", markup.CalloutSymbol);
            Assert.Equal("MOI", markup.ElevSymbol);
        }
    }
}
