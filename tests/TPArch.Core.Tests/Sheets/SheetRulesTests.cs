using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Bộ bản vẽ trên Model (R1b, spec docs/specs/ui/README.md mục 4).</summary>
    public class SheetRulesTests
    {
        private static SheetFrame Sheet(string name, string group, int sort) =>
            new SheetFrame { Name = name, Group = group, SortIndex = sort };

        [Fact]
        public void Place_Keeping_User_Offset_Follows_Want_Until_User_Moves_Frame()
        {
            var frame = new SheetFrame();

            // Lần đầu (chưa ghi chỗ đặt): đặt đúng chỗ module muốn, ghi lại.
            Assert.Equal(new Vector2(100, 200), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(0, 0), new Vector2(100, 200)));
            Assert.True(frame.Placed);
            Assert.Equal(100, frame.PlacedX);

            // Khung vẫn ở chỗ tool đặt, hình đổi → khung đi theo.
            Assert.Equal(new Vector2(150, 200), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(100, 200), new Vector2(150, 200)));

            // Người dùng dời khung +3000 → tool đặt lại giữ độ lệch, kể cả khi hình đổi chỗ.
            Assert.Equal(new Vector2(3150, 200), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(3150, 200), new Vector2(150, 200)));
            Assert.Equal(new Vector2(3250, 250), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(3150, 200), new Vector2(250, 250)));
            Assert.Equal(250, frame.PlacedX);
            Assert.Throws<System.ArgumentNullException>(() => SheetRules.PlaceKeepingUserOffset(null!, Vector2.Zero, Vector2.Zero));
        }

        [Fact]
        public void Place_Keeping_User_Offset_Keeps_Old_Frame_Where_It_Is_When_Only_Moving()
        {
            // Khung vẽ trước 24/11 (chưa ghi chỗ đặt), có thể người dùng đã dời: chỉ dời (khổ / tỷ lệ không đổi) → giữ chỗ, ghi độ lệch cho lần sau.
            var frame = new SheetFrame();
            Assert.Equal(new Vector2(3000, 0), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(3000, 0), new Vector2(0, 0), keepUnknown: true));
            Assert.Equal(new Vector2(3100, 0), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(3000, 0), new Vector2(100, 0), keepUnknown: true));

            // Đổi khổ / tỷ lệ khung cũ chưa ghi → đặt đúng chỗ hình muốn.
            var resized = new SheetFrame();
            Assert.Equal(new Vector2(-500, 10), SheetRules.PlaceKeepingUserOffset(resized, new Vector2(3000, 0), new Vector2(-500, 10)));
        }

        [Fact]
        public void Sheet_Frame_Placed_Is_Optional_In_Old_Data_And_Round_Trips()
        {
            SheetFrame old = SheetStorage.Sheets.Unwrap(new TPArch.Core.Persistence.DataEnvelope(SheetStorage.SheetType, 1, "{\"id\":\"a\",\"paper\":\"A3\",\"scale\":50}"));
            Assert.False(old.Placed);

            var frame = new SheetFrame { Placed = true, PlacedX = 12.5, PlacedY = -3 };
            SheetFrame back = SheetStorage.Sheets.Unwrap(SheetStorage.Sheets.Wrap(frame));
            Assert.True(back.Placed);
            Assert.Equal(12.5, back.PlacedX);
            Assert.Equal(-3, back.PlacedY);
            Assert.Equal(1, SheetStorage.Sheets.CurrentVersion); // trường thêm tùy chọn — không tăng schema (bản cài cũ vẫn đọc được)
        }

        [Fact]
        public void Size_Is_Paper_Times_Scale()
        {
            var a1 = new SheetFrame { Paper = "A1", Scale = 100, Landscape = true };
            Assert.Equal((84100.0, 59400.0), SheetRules.Size(a1));

            var a3 = new SheetFrame { Paper = "A3", Scale = 25, Landscape = false };
            Assert.Equal((297 * 25.0, 420 * 25.0), SheetRules.Size(a3));
        }

        [Fact]
        public void Renumber_Per_Group_In_Order()
        {
            var sheets = new List<SheetFrame>
            {
                Sheet("Bố trí nội thất", "Nội thất", 1),
                Sheet("Mặt bằng tầng 2", "Kiến trúc", 2),
                Sheet("Mặt bằng tầng 1", "Kiến trúc", 1),
            };

            Assert.Equal(3, SheetRules.Renumber(sheets));

            Assert.Equal(new[] { "KT-01", "KT-02", "NT-01" }, SheetRules.Ordered(sheets).Select(s => s.Number).ToArray());
            Assert.Equal("Mặt bằng tầng 1", SheetRules.Ordered(sheets)[0].Name);
            Assert.Equal(0, SheetRules.Renumber(sheets));
        }

        [Fact]
        public void Move_Swaps_Within_Group_Only()
        {
            var sheets = new List<SheetFrame>
            {
                Sheet("T1", "Kiến trúc", 1),
                Sheet("T2", "Kiến trúc", 2),
                Sheet("NT", "Nội thất", 1),
            };
            SheetRules.Renumber(sheets);
            string t2 = sheets[1].Id;

            Assert.True(SheetRules.Move(sheets, t2, -1));
            SheetRules.Renumber(sheets);
            Assert.Equal("KT-01", sheets.Single(s => s.Id == t2).Number);
            Assert.False(SheetRules.Move(sheets, t2, -1)); // đã ở đầu nhóm
            Assert.Equal(3, SheetRules.NextSortIndex(sheets, "Kiến trúc"));
        }

        [Fact]
        public void Frame_Has_Title_Block_Inside_Margins()
        {
            var sheet = new SheetFrame { Paper = "A1", Scale = 100, Name = "Mặt bằng tầng 1", Number = "KT-01", Date = "19/10/2026" };
            SheetDrawing d = SheetRules.Frame(sheet, new TitleInfo { Project = "Nhà phố", Owner = "Ông A" });

            Assert.Equal(84100, d.Width, 6);
            Assert.Contains(d.Texts, t => t.Text == "KT-01");
            Assert.Contains(d.Texts, t => t.Text == "MẶT BẰNG TẦNG 1");
            Assert.Contains(d.Texts, t => t.Text == "NHÀ PHỐ");
            Assert.Contains(d.Texts, t => t.Text == "1:100");
            Assert.All(d.Texts, t => Assert.True(t.Position.X > 2500 && t.Position.X < 84100 - 1000)); // trong lề 25 / 10 mm
        }

        [Fact]
        public void Index_Table_Lists_Sheets_In_Order()
        {
            var sheets = new List<SheetFrame> { Sheet("Mặt bằng tầng 2", "Kiến trúc", 2), Sheet("Mặt bằng tầng 1", "Kiến trúc", 1) };
            SheetRules.Renumber(sheets);

            SheetDrawing d = TableDrawing.Build(SheetRules.IndexTable(sheets, 100));

            List<string> names = d.Texts.Select(t => t.Text).ToList();
            Assert.True(names.IndexOf("Mặt bằng tầng 1") < names.IndexOf("Mặt bằng tầng 2"));
            Assert.Contains("DANH MỤC BẢN VẼ", names);
            Assert.Equal(4 * 700, d.Height, 6); // tiêu đề + đầu bảng + 2 dòng, mỗi dòng 7 mm × 100
        }

        [Fact]
        public void Paper_Frame_Times_Scale_Equals_Real_Frame()
        {
            // Block khung cỡ giấy, bản chèn Scale = tỷ lệ (người dùng chốt 23/11): hình cỡ giấy × 25 = hình ở 1:25.
            var sheet = new SheetFrame { Paper = "A3", Landscape = true, Scale = 25, Name = "MB" };
            SheetDrawing real = SheetRules.Frame(sheet, new TitleInfo());
            SheetDrawing paper = SheetRules.PaperFrame(sheet, new TitleInfo());
            Assert.Equal(25, sheet.Scale, 6); // không đổi khung của bên gọi
            Assert.Equal(420, paper.Width, 6);
            Assert.Equal(297, paper.Height, 6);
            Assert.Equal(real.Thick.Count, paper.Thick.Count);
            for (int k = 0; k < real.Thick.Count; k++)
            {
                Assert.Equal(real.Thick[k].Start.X, paper.Thick[k].Start.X * 25, 6);
                Assert.Equal(real.Thick[k].End.Y, paper.Thick[k].End.Y * 25, 6);
            }

            Assert.Equal(real.Texts.Count, paper.Texts.Count);
            Assert.All(real.Texts.Zip(paper.Texts, (a, b) => (a, b)), t => Assert.Equal(t.a.Height, t.b.Height * 25, 6));
        }

        [Fact]
        public void Block_Name_Is_Paper_And_Orientation_Only()
        {
            Assert.Equal("TPA_KHUNG_A1N", SheetObjects.BlockName(new SheetFrame { Paper = "A1", Landscape = true, Scale = 100 }));
            Assert.Equal("TPA_KHUNG_A1N", SheetObjects.BlockName(new SheetFrame { Paper = "A1", Landscape = true, Scale = 50 }));
            Assert.True(SheetObjects.IsPaperBlock("TPA_KHUNG_A3D"));
            Assert.False(SheetObjects.IsPaperBlock("TPA_KHUNG_A3N_25"));
            Assert.False(SheetObjects.IsPaperBlock("TPA_TEN_BV_x"));
        }

        [Fact]
        public void Scale_From_Insert_Reads_Scale_X()
        {
            Assert.Equal(50, SheetObjects.ScaleFromInsert("TPA_KHUNG_A3N", 25, 50), 6);
            Assert.Equal(50, SheetObjects.ScaleFromInsert("TPA_KHUNG_A3N", 25, -50), 6);
            Assert.Equal(50, SheetObjects.ScaleFromInsert("TPA_KHUNG_A3N_25", 25, 2), 6); // block cỡ thật cũ: Scale 2 = gấp đôi
        }
    }
}
