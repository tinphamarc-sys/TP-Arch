using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class DoorBoardsTests
    {
        private static DoorBoardDoor Door(string code, double w = 900, double h = 2400, double sill = 0) =>
            new DoorBoardDoor { Code = code, Width = w, Height = h, Sill = sill, Depth = 200 };

        [Fact]
        public void One_Column_Per_Code_Counting_Only_Scanned_Doors()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D10"), Door("S2", 1200, 1500, 900), Door("D1"), Door("d1"), Door("D2") });

            Assert.Equal(new[] { "D1", "D2", "D10", "S2" }, columns.Select(c => c.Code).ToArray());
            Assert.Equal(new[] { 2, 1, 1, 1 }, columns.Select(c => c.Count).ToArray());
            Assert.True(columns[3].IsWindow);
            Assert.False(columns[0].IsWindow);
            Assert.Equal("02 BỘ", DoorBoardRules.CountText(columns[0].Count));
        }

        [Fact]
        public void Name_Defaults_By_Kind_And_Is_Upper_Case()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1"), Door("S1", 1200, 1500, 900), new DoorBoardDoor { Code = "D2", Name = "Cửa đi 6 cánh", Width = 5400, Height = 3100 } });

            Assert.Equal("CỬA ĐI", DoorBoardRules.NameText(columns[0]));
            Assert.Equal("CỬA ĐI 6 CÁNH", DoorBoardRules.NameText(columns[1]));
            Assert.Equal("CỬA SỔ", DoorBoardRules.NameText(columns[2]));
        }

        [Fact]
        public void A3_Frame_At_Scale_And_Three_Columns_Per_Sheet()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { "D1", "D2", "D3", "D4" }.Select(c => Door(c)));
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 100, new Vector2(1000, 2000), 3);

            DoorBoardPart frame = parts.Single(p => p.Key == "s0/frame");
            Assert.True(frame.Closed);
            Assert.Equal(new Vector2(1000, 2000), frame.Points[0]);
            Assert.Equal(new Vector2(1000 + 42000, 2000 + 29700), frame.Points[2]);
            DoorBoardPart second = parts.Single(p => p.Key == "s1/frame");
            Assert.Equal(1000 + ((420 + 20) * 100), second.Points[0].X, 6); // khung kế bên phải, cách 20 mm giấy
            Assert.Equal(4, parts.Count(p => p.Key.EndsWith("/tag")));
            Assert.Equal(2, parts.Count(p => p.Kind == DoorBoardPartKinds.Level)); // mỗi khung một ký hiệu sàn
            Assert.All(parts.Where(p => p.Key.StartsWith("s0/") || p.Key.StartsWith("s1/")).Select(p => p.Key), k => Assert.True(k.Length > 3));
        }

        [Fact]
        public void Table_Keeps_The_Same_Margin_On_All_Four_Sides_And_Level_Sits_In_The_Label_Column()
        {
            List<DoorBoardPart> parts = DoorBoardRules.Layout(DoorBoardRules.Columns(new[] { "D1", "D2", "D3" }.Select(c => Door(c))), 100, Vector2.Zero, 3);

            DoorBoardPart table = parts.Single(p => p.Key == "s0/table");
            double m = DoorBoardRules.Margin * 100; // 30 mm giấy ở 1/100 = 3000 (người dùng 10/12)
            Assert.Equal(3000, m, 6);
            Assert.Equal(m, table.Points[0].X, 6);
            Assert.Equal(m, table.Points[0].Y, 6);
            Assert.Equal(42000 - m, table.Points[2].X, 6);
            Assert.Equal(29700 - m, table.Points[2].Y, 6);

            DoorBoardPart level = parts.Single(p => p.Kind == DoorBoardPartKinds.Level);
            double labelRight = m + (DoorBoardRules.LabelWidth * 100);
            Assert.InRange(level.Points[0].X, m, labelRight); // trong cột nhãn, không đè hình cửa
            Assert.Equal(parts.Single(p => p.Key == "s0/floor").Points[0].Y, level.Points[0].Y, 6); // mũi cos đúng nét sàn (10/12 — như hình 1 người dùng)
            Assert.True(LevelMarkTemplates.TriangleNameBase >= 0.5); // chữ "SÀN HOÀN THIỆN" nằm TRÊN nét sàn, chừa dấu nặng của "Ệ"
            Assert.Equal(100, parts.Single(p => p.Key == "s0/floor").Scale, 6); // nét trục: tỷ lệ nét theo tỷ lệ bảng
        }

        [Fact]
        public void Table_Is_Centred_When_Fewer_Columns()
        {
            List<DoorBoardPart> parts = DoorBoardRules.Layout(DoorBoardRules.Columns(new[] { Door("D1") }), 100, Vector2.Zero, 3);

            DoorBoardPart table = parts.Single(p => p.Key == "s0/table");
            double left = table.Points[0].X;
            double right = table.Points[2].X;
            Assert.Equal(42000 - right, left, 6);
        }

        [Fact]
        public void Door_Stands_On_The_Floor_Line_Window_From_Its_Sill()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1", 900, 2400), Door("S1", 1200, 1500, 900) });
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 100, Vector2.Zero, 3);
            double floor = parts.Single(p => p.Key == "s0/floor").Points[0].Y;

            DoorBoardPart door = parts.Single(p => p.Key == "d/D1/md");
            Assert.Equal(floor, door.Points.Min(p => p.Y), 6);
            Assert.Equal(floor + 2400, door.Points.Max(p => p.Y), 6);
            Assert.Equal(900, door.Points.Max(p => p.X) - door.Points.Min(p => p.X), 6);

            DoorBoardPart window = parts.Single(p => p.Key == "d/S1/md");
            Assert.Equal(floor + 900, window.Points.Min(p => p.Y), 6);
            Assert.Equal(floor + 2400, window.Points.Max(p => p.Y), 6);

            // Cửa đi: dim rộng + cao; cửa sổ: rộng + bậu + cao + tổng (B6).
            Assert.Equal(new[] { "dim-h", "dim-p", "dim-w" }, Keys(parts, "d/D1/dim-")); // dim-p = dim rộng mặt bằng
            Assert.Equal(new[] { "dim-h", "dim-sill", "dim-total", "dim-w" }, Keys(parts, "d/S1/dim-").Where(k => k != "dim-p").ToArray());
            DoorBoardPart total = parts.Single(p => p.Key == "d/S1/dim-total");
            Assert.Equal(2400, total.Points[1].Y - total.Points[0].Y, 6);
            Assert.Equal(2 * 700, window.Points.Min(p => p.X) - total.DimLine.X, 6); // hàng tổng cách mép 2 khoảng hàng (7 mm × 100)
        }

        [Fact]
        public void Sample_Views_Use_The_Shared_Block_Otherwise_Polylines()
        {
            var sample = new DoorSample { View = DoorViewKind.Elevation, Width = 900, Height = 2400 };
            var withSample = new DoorBoardDoor { Code = "D1", Width = 900, Height = 2400, Elevation = sample };
            List<DoorBoardPart> parts = DoorBoardRules.Layout(DoorBoardRules.Columns(new[] { withSample, Door("D2") }), 100, Vector2.Zero, 3);

            Assert.Equal(DoorBoardPartKinds.Sample, parts.Single(p => p.Key == "d/D1/md").Kind);
            Assert.Equal(DoorBoardPartKinds.Polyline, parts.Single(p => p.Key == "d/D1/mb").Kind); // chưa có mẫu mặt bằng
            Assert.Equal(DoorBoardPartKinds.Polyline, parts.Single(p => p.Key == "d/D2/md").Kind);
            Assert.Contains(parts, p => p.Key == "d/D2/mb-leaf");
        }

        [Fact]
        public void Content_Changes_Only_For_The_Changed_Door()
        {
            // Nét sàn chung theo cửa rộng / cao nhất (B10) — D3 lớn nhất nên đổi D2 không dời nét sàn.
            List<DoorBoardPart> before = DoorBoardRules.Layout(DoorBoardRules.Columns(new[] { Door("D1"), Door("D2"), Door("D3", 1200) }), 100, Vector2.Zero, 3);
            List<DoorBoardPart> after = DoorBoardRules.Layout(DoorBoardRules.Columns(new[] { Door("D1"), Door("D2", 1000), Door("D3", 1200) }), 100, Vector2.Zero, 3);

            Dictionary<string, string> a = before.ToDictionary(p => p.Key, p => p.Content);
            List<string> changed = after.Where(p => !a.TryGetValue(p.Key, out string? c) || c != p.Content).Select(p => p.Key).ToList();
            Assert.NotEmpty(changed);
            Assert.All(changed, k => Assert.StartsWith("d/D2/", k));
        }

        [Fact]
        public void Board_Round_Trips()
        {
            var board = new DoorBoard { Scale = 50, X = 1, Y = 2 };
            board.Doors.Add(new DoorBoardEntry { DoorId = "o1", WallHandle = 42 });
            board.Items["s0/frame"] = new DoorBoardItem { Handle = 7, Shape = "a", Content = "b" };

            DoorBoard back = DoorBoardRules.Boards.Unwrap(DoorBoardRules.Boards.Wrap(board));

            Assert.Equal(50, back.Scale);
            Assert.Equal(3, back.PerSheet);
            Assert.Equal(42, back.Doors.Single().WallHandle);
            Assert.Equal(7, back.Items["s0/frame"].Handle);
        }

        [Fact]
        public void Plan_Sample_Sits_On_Opening_Side_Face_Of_The_Wall_Band()
        {
            var sample = new DoorSample
            {
                View = DoorViewKind.Plan, Width = 900, Height = 900, Depth = 200,
                Shapes = new List<DoorSampleShape> { DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(0, -200), 0), new BulgePoint(new Vector2(900, -200), 0) }, false) },
            };
            DoorBoardDoor door = Door("D1");
            door.Depth = 220;
            door.Plan = sample;

            List<DoorBoardPart> parts = DoorBoardRules.PlanView("d/D1/", DoorBoardRules.Columns(new[] { door })[0], new Vector2(1000, 500), 100);

            DoorBoardPart mb = parts.Single(p => p.Key == "d/D1/mb");
            Assert.Equal(DoorBoardPartKinds.Sample, mb.Kind);
            Assert.Equal(new Vector2(550, 610), mb.Points[0]); // góc bản lề trên mặt tường phía mở (tâm 500 + dày 220 / 2)
            Assert.Equal(900, mb.DoorHeight);
            DoorBoardPart dim = parts.Single(p => p.Key == "d/D1/dim-p");
            Assert.Equal(390, dim.Points[0].Y); // dim dưới mặt tường còn lại
        }

        [Fact]
        public void Sample_Door_Block_Uses_The_Shared_Block_Name()
        {
            var sample = new DoorSample
            {
                View = DoorViewKind.Elevation, Width = 900, Height = 2400,
                Shapes = new List<DoorSampleShape> { DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(0, 0), 0), new BulgePoint(new Vector2(900, 2400), 0) }, false) },
            };

            DeployDoorBlock block = RoomDeployRules.SampleDoorBlock("D1", DoorViewKind.Elevation, sample, 900, 2400, new Vector2(5, 6), DeploySource.None);

            Assert.Equal(DoorSamples.BlockName("D1", DoorViewKind.Elevation, sample, 900, 2400), block.Name);
            Assert.Equal(new Vector2(5, 6), block.Position);
            Assert.Single(block.Polylines);
        }

        [Fact]
        public void Door_Type_Construction_Is_Optional_And_Round_Trips()
        {
            DoorType old = TPArch.Core.Persistence.JsonCodec.Deserialize<DoorType>("{\"code\":\"D1\"}");
            Assert.Equal(string.Empty, old.Construction);

            var type = new DoorType { Code = "D2", Construction = "Khung nhôm, kính cường lực 8 ly" };
            Assert.Equal(type.Construction, type.Clone().Construction);
        }

        [Fact]
        public void Sheet_Moved_Alone_Draws_Its_New_Items_At_The_New_Spot()
        {
            // 11/12 (ảnh): dời riêng khung 2 rồi chọn cấu tạo → chữ cấu tạo của khung 2 phải ở chỗ mới; khung 1 đứng yên; dấu nội dung không đổi khi dời.
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { "D1", "D2", "D3", "D4" }.Select(c => Door(c)));
            columns[3].Door.Construction = "Gỗ cánh phẳng";
            var board = new DoorBoard { X = 1000, Y = 2000 };
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 100, board.Origin, 3);
            Assert.All(parts.Where(p => p.Key.StartsWith("s1/", System.StringComparison.Ordinal) || p.Key.StartsWith("d/D4/", System.StringComparison.Ordinal)), p => Assert.Equal(1, p.Sheet));
            Assert.All(parts.Where(p => p.Key.StartsWith("d/D1/", System.StringComparison.Ordinal)), p => Assert.Equal(0, p.Sheet));

            board.AddShift(1, new Vector2(500, 70000));
            Dictionary<string, string> before = parts.ToDictionary(p => p.Key, p => p.Content);
            Vector2 build = parts.Single(p => p.Key == "d/D4/build").Points[0];
            Vector2 tag = parts.Single(p => p.Key == "d/D1/tag").Points[0];
            DoorBoardRules.ApplySheetShifts(parts, board);

            Assert.Equal(build + new Vector2(500, 70000), parts.Single(p => p.Key == "d/D4/build").Points[0]);
            Assert.Equal(tag, parts.Single(p => p.Key == "d/D1/tag").Points[0]);
            DoorBoardPart dim = parts.First(p => p.Key.StartsWith("d/D4/dim", System.StringComparison.Ordinal));
            Assert.Equal(dim.Points[0].Y - 70000, DoorBoardRules.Layout(columns, 100, new Vector2(1000, 2000), 3).Single(p => p.Key == dim.Key).Points[0].Y, 6);

            DoorBoard back = DoorBoardRules.Boards.Unwrap(DoorBoardRules.Boards.Wrap(board));
            Assert.Equal(new Vector2(500, 70000), back.ShiftOf(1));
            Assert.Equal(Vector2.Zero, back.ShiftOf(0));
            Assert.Null(DoorBoardRules.Boards.Unwrap(DoorBoardRules.Boards.Wrap(new DoorBoard())).SheetShifts); // bảng cũ / chưa dời: không ghi khóa
            Assert.Equal(before["d/D4/build"], DoorBoardRules.Layout(columns, 100, board.Origin, 3).Single(p => p.Key == "d/D4/build").Content);
        }

        [Fact]
        public void A4_Frame_At_1_50_With_15mm_Margin_Door_Stays_True_Size()
        {
            // 16/12: 1/50 → khung A4 ngang, lề 15 mm giấy; khung / chữ / ký hiệu nhỏ đi theo tỷ lệ, hình cửa vẫn kích thước thật.
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1", 900, 2400), Door("S1", 1200, 1500, 900), Door("D2", 1800, 2700), Door("D3") });
            List<DoorBoardPart> a4 = DoorBoardRules.Layout(columns, 50, new Vector2(1000, 2000), 3, paper: DoorBoardRules.PaperA4);
            List<DoorBoardPart> a3 = DoorBoardRules.Layout(columns, 100, new Vector2(1000, 2000), 3, paper: DoorBoardRules.PaperA3);

            DoorBoardPart frame = a4.Single(p => p.Key == "s0/frame");
            Assert.Equal(new Vector2(1000, 2000), frame.Points[0]);
            Assert.Equal(new Vector2(1000 + 14850, 2000 + 10500), frame.Points[2]);
            Assert.Equal(1000 + ((297 + 20) * 50), a4.Single(p => p.Key == "s1/frame").Points[0].X, 6);

            DoorBoardPart table = a4.Single(p => p.Key == "s0/table");
            Assert.Equal(1000 + 750, table.Points[0].X, 6);
            Assert.Equal(2000 + 750, table.Points[0].Y, 6);
            Assert.Equal(1000 + 14850 - 750, table.Points[2].X, 6);
            Assert.Equal(2000 + 10500 - 750, table.Points[2].Y, 6);

            foreach (string code in new[] { "D1", "S1", "D2" })
            {
                Assert.Equal(Size(a3.Single(p => p.Key == "d/" + code + "/md")), Size(a4.Single(p => p.Key == "d/" + code + "/md")));
                Assert.Equal(Size(a3.Single(p => p.Key == "d/" + code + "/mb")), Size(a4.Single(p => p.Key == "d/" + code + "/mb")));
            }

            // Cửa cao nhất (2,7 m) vẫn nằm dưới hàng KÍ HIỆU; khoảng dim = 7 mm giấy × 50.
            double head = a4.Single(p => p.Key == "s0/row-head").Points[0].Y;
            Assert.True(a4.Single(p => p.Key == "d/D2/md").Points.Max(p => p.Y) < head);
            DoorBoardPart dim = a4.Single(p => p.Key == "d/D1/dim-w");
            Assert.Equal(350, dim.Points[0].Y - dim.DimLine.Y, 6);
            Assert.Equal(DoorBoardRules.BodyText * 50, a4.Single(p => p.Key == "d/D1/count").Height, 6);
        }

        [Fact]
        public void New_Board_Defaults_To_1_50_A4_And_T_Toggles_To_1_100_A3()
        {
            var board = new DoorBoard();
            board.UseScale(DoorBoardRules.NewBoardScale);
            Assert.Equal(50, board.Scale);
            Assert.Equal(DoorBoardRules.PaperA4, board.Paper);
            Assert.Equal("1/50 A4", DoorBoardRules.ScaleLabel(board.Scale, board.Paper));

            board.UseScale(DoorBoardRules.ToggleScale(board.Scale));
            Assert.Equal(100, board.Scale);
            Assert.Equal(DoorBoardRules.PaperA3, board.Paper);
            Assert.Equal("1/100 A3", DoorBoardRules.ScaleLabel(board.Scale, board.Paper));
            Assert.Equal(50, DoorBoardRules.ToggleScale(100));

            DoorBoard back = DoorBoardRules.Boards.Unwrap(DoorBoardRules.Boards.Wrap(WithScale(50)));
            Assert.Equal(DoorBoardRules.PaperA4, back.Paper);
            Assert.Equal(50, back.Scale);
        }

        [Fact]
        public void Old_Board_Without_Paper_Reads_As_A3()
        {
            DoorBoard old = TPArch.Core.Persistence.JsonCodec.Deserialize<DoorBoard>("{\"scale\":100,\"x\":0,\"y\":0}");
            Assert.Equal(DoorBoardRules.PaperA3, old.Paper);
            Assert.Equal(100, old.Scale);
            Assert.Equal(DoorBoardRules.PaperA3, new DoorBoard().Paper);
            Assert.Equal(DoorBoardRules.PaperSize(null), DoorBoardRules.PaperSize(DoorBoardRules.PaperA3));
            Assert.Equal((297.0, 210.0, 15.0), DoorBoardRules.PaperSize("a4"));
        }

        [Fact]
        public void Wide_Doors_Take_One_Or_Two_Per_A4_Sheet_And_Stay_Inside_Their_Column()
        {
            // 17/12 (ảnh người dùng): cửa trượt 4 m + cửa xếp 4,8 m tràn sang cột bên → tool tự chia 1–2 cửa / tờ, cột rộng theo cửa, giãn kín bề ngang bảng.
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1", 900, 2200), Door("D2", 4000, 2800), Door("D3", 4800, 2800) });
            List<List<(DoorBoardColumn Column, double Width)>> packed = DoorBoardRules.Pack(columns, 50, DoorBoardRules.PaperA4, 3);

            Assert.Equal(2, packed.Count);
            Assert.Equal(new[] { "D1", "D2" }, packed[0].Select(c => c.Column.Code).ToArray());
            Assert.Equal(new[] { "D3" }, packed[1].Select(c => c.Column.Code).ToArray());
            double avail = 297 - (2 * 15) - DoorBoardRules.LabelWidth;
            Assert.All(packed, sheet => Assert.Equal(avail, sheet.Sum(c => c.Width), 6)); // khung có cửa rộng: cột kín bề ngang bảng
            Assert.Equal(2, DoorBoardRules.Sheets(columns, 50, DoorBoardRules.PaperA4, 3));

            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 50, Vector2.Zero, 3, paper: DoorBoardRules.PaperA4);
            foreach (string code in new[] { "D1", "D2", "D3" })
            {
                int sheet = parts.Single(p => p.Key == "d/" + code + "/md").Sheet;
                List<double> lines = parts.Where(p => p.Sheet == sheet && (p.Key.Contains("/col-") || p.Key.EndsWith("/table"))).SelectMany(p => p.Points.Select(q => q.X)).Distinct().OrderBy(x => x).ToList();
                DoorBoardPart door = parts.Single(p => p.Key == "d/" + code + "/md");
                double left = parts.Single(p => p.Key == "d/" + code + "/dim-h").DimLine.X;
                double right = door.Points.Max(p => p.X);
                double colLeft = lines.Last(x => x <= left);
                double colRight = lines.First(x => x >= right);
                Assert.True(lines.Count(x => x > left && x < right) == 0, code + " đè đường kẻ cột");
                Assert.True(left - colLeft >= DoorBoardRules.DimTextRoom * 50 - 1e-6, code + " dim cao sát mép cột");
                Assert.True(colRight - right > 0, code);
            }
        }

        [Fact]
        public void Ordinary_Doors_Keep_Three_Equal_Columns()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1"), Door("D2", 1200), Door("S1", 1500, 1500, 900), Door("D4") });
            List<List<(DoorBoardColumn Column, double Width)>> packed = DoorBoardRules.Pack(columns, 50, DoorBoardRules.PaperA4, 3);

            double standard = (297 - 30 - DoorBoardRules.LabelWidth) / 3;
            Assert.Equal(new[] { 3, 1 }, packed.Select(s => s.Count).ToArray());
            Assert.All(packed.SelectMany(s => s), c => Assert.Equal(standard, c.Width, 6));
        }

        [Fact]
        public void Door_Wider_Than_The_Table_Gets_A_Sheet_Of_Its_Own()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1"), Door("D2", 14000), Door("D3") });
            List<List<(DoorBoardColumn Column, double Width)>> packed = DoorBoardRules.Pack(columns, 50, DoorBoardRules.PaperA4, 3);

            Assert.Equal(new[] { "D1", "D2", "D3" }, packed.Select(s => string.Join(",", s.Select(c => c.Column.Code))).ToArray());
            Assert.Equal(297 - 30 - DoorBoardRules.LabelWidth, packed[1][0].Width, 6); // bằng bề ngang bảng, không lấn khung
            Assert.Single(DoorBoardRules.Pack(new List<DoorBoardColumn>(), 50, DoorBoardRules.PaperA4, 3)); // bảng trống: một khung
        }

        [Fact]
        public void Floor_Line_Splits_Spare_Height_Between_Plan_And_Elevation()
        {
            // 17/12: vùng mặt bằng vừa đủ (cánh mở lớn nhất + tường + dim), vùng mặt đứng theo cửa cao nhất, phần dư chia đôi; mặt bằng nằm giữa vùng của nó.
            DoorBoardDoor sliding = Door("D2", 4000, 2800);
            sliding.Plan = new DoorSample { View = DoorViewKind.Plan, Width = 4000, Height = 150 }; // cửa trượt: mẫu MB nhô 150
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1", 900, 2200), sliding });
            (double floor, double plan) = DoorBoardRules.Levels(columns, 50, DoorBoardRules.PaperA4);
            double yHead = 210 - 15 - DoorBoardRules.HeadRow;
            double yCount = 15 + DoorBoardRules.BuildRow + DoorBoardRules.CountRow;
            double planNeed = (2 * DoorBoardRules.PlanPad) + (2 * DoorBoardRules.DimSpace) + (200 / 50.0) + (900 / 50.0);
            double elevationNeed = (2800 / 50.0) + DoorBoardRules.ElevationHeadroom;
            double spare = yHead - yCount - planNeed - elevationNeed;

            Assert.InRange(floor - yCount - planNeed, (spare / 2) - (DoorBoardRules.FloorStep / 2) - 1e-6, (spare / 2) + (DoorBoardRules.FloorStep / 2) + 1e-6);
            double wallBottom = plan - (200 / 50.0 / 2);
            double below = wallBottom - DoorBoardRules.DimSpace - yCount;
            double above = floor - DoorBoardRules.DimSpace - DoorBoardRules.DimTextRoom - (plan + (200 / 50.0 / 2) + (900 / 50.0));
            Assert.InRange(below - above, -1e-6, 1e-6); // mặt bằng nằm giữa vùng

            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 50, Vector2.Zero, 3, paper: DoorBoardRules.PaperA4);
            Assert.Equal(floor * 50, parts.Single(p => p.Key == "s0/floor").Points[0].Y, 6);
            Assert.True(parts.Single(p => p.Key == "d/D1/mb-leaf").Points.Max(p => p.Y) < parts.Single(p => p.Key == "d/D1/dim-w").DimLine.Y); // cánh mở dưới dim rộng mặt đứng
            Assert.True(parts.Single(p => p.Key == "d/D1/dim-p").DimLine.Y > yCount * 50); // dim mặt bằng trên hàng SỐ LƯỢNG
        }

        [Fact]
        public void Tall_Door_Still_Fits_Under_The_Head_Row()
        {
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D4", 1400, 3400), Door("S1", 1500, 1800, 900), Door("D5", 900, 2400) });
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 50, Vector2.Zero, 3, paper: DoorBoardRules.PaperA4);
            double head = parts.Single(p => p.Key == "s0/row-head").Points[0].Y;

            Assert.True(parts.Single(p => p.Key == "d/D4/md").Points.Max(p => p.Y) <= head - (DoorBoardRules.ElevationHeadroom * 50) + 1e-6);
            Assert.True(parts.Single(p => p.Key == "d/D5/mb-leaf").Points.Max(p => p.Y) < parts.Single(p => p.Key == "d/D5/dim-w").DimLine.Y);
        }

        [Fact]
        public void Moved_Item_Keeps_Its_Own_Offset_And_Old_Items_Read_The_Anchor_From_Content()
        {
            // 17/12: người dùng dời riêng chữ cấu tạo rồi đổi cấu tạo → vẽ lại ở chỗ đã dời; bảng cũ chưa ghi mốc → mốc = điểm đầu trong dấu nội dung.
            List<DoorBoardColumn> columns = DoorBoardRules.Columns(new[] { Door("D1"), Door("D2") });
            columns[0].Door.Construction = "Gỗ";
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, 50, Vector2.Zero, 3, paper: DoorBoardRules.PaperA4);
            DoorBoardPart build = parts.Single(p => p.Key == "d/D1/build");
            Assert.Equal(build.Points[0].X, DoorBoardRules.ContentAnchor(build.Content)!.Value.X, 2);
            Assert.Equal(build.Points[0].Y, DoorBoardRules.ContentAnchor(build.Content)!.Value.Y, 2);
            Assert.Null(DoorBoardRules.ContentAnchor("hỏng"));

            var board = new DoorBoard();
            var item = new DoorBoardItem { Handle = 1, Content = build.Content };
            item.AddOffset(new Vector2(300, -200));
            item.Mark(new Vector2(10, 20));
            board.Items["d/D1/build"] = item;
            Vector2 before = build.Points[0];
            Vector2 tag = parts.Single(p => p.Key == "d/D1/tag").Points[0];
            DoorBoardRules.ApplyItemOffsets(parts, board);
            Assert.Equal(before + new Vector2(300, -200), build.Points[0]);
            Assert.Equal(tag, parts.Single(p => p.Key == "d/D1/tag").Points[0]); // mục khác đứng yên

            DoorBoard back = DoorBoardRules.Boards.Unwrap(DoorBoardRules.Boards.Wrap(board));
            Assert.Equal(new Vector2(300, -200), back.Items["d/D1/build"].OffsetOf());
            Assert.Equal(10, back.Items["d/D1/build"].At!.X);
            item.AddOffset(new Vector2(-300, 200));
            Assert.Null(item.Offset); // dời về chỗ cũ: không ghi
            DoorBoardItem old = TPArch.Core.Persistence.JsonCodec.Deserialize<DoorBoardItem>("{\"h\":5,\"shape\":\"A\",\"content\":\"x\"}");
            Assert.Null(old.At);
            Assert.Equal(Vector2.Zero, old.OffsetOf());
        }

        private static DoorBoard WithScale(double scale)
        {
            var board = new DoorBoard();
            board.UseScale(scale);
            return board;
        }

        private static (double W, double H) Size(DoorBoardPart part) =>
            (System.Math.Round(part.Points.Max(p => p.X) - part.Points.Min(p => p.X), 6), System.Math.Round(part.Points.Max(p => p.Y) - part.Points.Min(p => p.Y), 6));

        private static string[] Keys(IEnumerable<DoorBoardPart> parts, string prefix) =>
            parts.Where(p => p.Key.StartsWith(prefix)).Select(p => p.Key.Substring(p.Key.LastIndexOf('/') + 1)).OrderBy(k => k).ToArray();
    }
}
