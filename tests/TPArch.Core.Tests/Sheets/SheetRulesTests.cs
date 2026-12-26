using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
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
        public void Place_Keeping_User_Offset_Leaves_Frame_Still_Unless_Frame_Is_Resized()
        {
            var frame = new SheetFrame();

            // Lần đầu đổi cỡ (chưa ghi chỗ đặt): đặt đúng chỗ module muốn, ghi lại.
            Assert.Equal(new Vector2(100, 200), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(0, 0), new Vector2(100, 200), resized: true));
            Assert.True(frame.Placed);
            Assert.Equal(100, frame.PlacedX);

            // Người dùng dời cả mặt bằng (hình muốn khung ở chỗ mới), khung không đổi cỡ → khung ĐỨNG YÊN (24/11), chỗ đặt ghi theo hình.
            Assert.Equal(new Vector2(100, 200), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(100, 200), new Vector2(2100, 200), resized: false));
            Assert.Equal(2100, frame.PlacedX);

            // Người dùng dời khung, khung không đổi cỡ → đứng yên.
            Assert.Equal(new Vector2(5000, 0), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(5000, 0), new Vector2(2100, 200), resized: false));
            Assert.Throws<System.ArgumentNullException>(() => SheetRules.PlaceKeepingUserOffset(null!, Vector2.Zero, Vector2.Zero));
        }

        [Fact]
        public void Place_Keeping_User_Offset_Resized_Frame_Follows_Figure_With_User_Offset()
        {
            var frame = new SheetFrame { Placed = true, PlacedX = 150, PlacedY = 200 };

            // Khung đang lệch +3000 so với chỗ tool đặt; đổi tỷ lệ → hình muốn khung ở (250, 250) → giữ độ lệch.
            Assert.Equal(new Vector2(3250, 250), SheetRules.PlaceKeepingUserOffset(frame, new Vector2(3150, 200), new Vector2(250, 250), resized: true));
            Assert.Equal(250, frame.PlacedX);

            // Khung vẽ trước 24/11 (chưa ghi chỗ đặt) đổi cỡ → đúng chỗ hình muốn.
            var old = new SheetFrame();
            Assert.Equal(new Vector2(-500, 10), SheetRules.PlaceKeepingUserOffset(old, new Vector2(3000, 0), new Vector2(-500, 10), resized: true));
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
        public void Frame_Fills_Lead_Checker_Phase_And_Project_Date_When_Sheet_Has_None()
        {
            var sheet = new SheetFrame { Paper = "A3", Scale = 100, Name = "MB", Number = "KT-01", Date = string.Empty };
            var info = new TitleInfo { Lead = "KTS Bình", Checker = "KTS Cường", Phase = "Thiết kế cơ sở", Date = "15/12/2026" };

            Dictionary<string, string> values = SheetObjects.Values(SheetRules.Frame(sheet, info));

            Assert.Equal("KTS Bình", values[SheetAttributeTags.Lead]);
            Assert.Equal("KTS Cường", values[SheetAttributeTags.Checker]);
            Assert.Equal("Thiết kế cơ sở", values[SheetAttributeTags.Phase]);
            Assert.Equal("15/12/2026", values[SheetAttributeTags.Date]);
        }

        [Fact]
        public void Frame_Keeps_Own_Sheet_Date_Over_Project_Date()
        {
            var sheet = new SheetFrame { Paper = "A3", Scale = 100, Name = "MB", Number = "KT-01", Date = "01/12/2026" };

            Dictionary<string, string> values = SheetObjects.Values(SheetRules.Frame(sheet, new TitleInfo { Date = "15/12/2026" }));

            Assert.Equal("01/12/2026", values[SheetAttributeTags.Date]);
        }

        [Fact]
        public void Partner_Edit_Of_Lead_Is_Reported_As_Project_Info_Not_Applied()
        {
            var sheet = new SheetFrame { Name = "MB" };
            SheetSyncResult result = SheetObjects.Apply(sheet, new[] { new FieldChange { Field = ChangeFields.AttributePrefix + SheetAttributeTags.Lead, Before = "A", After = "B" } });

            Assert.False(result.Changed);
            Assert.Equal("B", result.ProjectEdits[SheetAttributeTags.Lead]);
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
        public void Left_Text_Stands_Off_The_Line_Unless_The_Column_Is_Just_Wide_Enough()
        {
            TableSpec Of(params string[] texts) => new TableSpec("BẢNG", new[] { "STT", "TÊN" }, new[] { 10.0, 30 }, texts.Select(t => (IReadOnlyList<string>)new[] { "1", t }).ToList(), 50, new[] { 1 });

            Assert.Equal(75, Of("Gạch").LeftMargin(1), 6); // 1,5 mm × 50
            Assert.Equal(75, Of().LeftMargin(1), 6);
            double tight = Of("Gạch", "Trần thạch cao 9").LeftMargin(1); // chữ gần đầy cột: lề hẹp lại, chữ vẫn một dòng
            Assert.InRange(tight, 0.001, 74.9);
            Assert.True(LetterWidths.Of("Trần thạch cao 9", 125) + (2 * tight) <= 1500.0001);
            Assert.Equal(75, Of("Gạch", "Trần thạch cao khung xương chìm sơn trắng").LeftMargin(1), 6); // đằng nào cũng xuống dòng: không bó lề vì nó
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
