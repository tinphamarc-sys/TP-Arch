using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Vẽ lại khối đường cắt, khung hình mà giữ phần người dùng đã sửa khi mở khối (AGENTS mục 29, 37).</summary>
    public class ViewPartsTests
    {
        private static PartLook Look(string shape, string dress = "layer-tool", string text = "") => new PartLook(ViewParts.Short(shape), ViewParts.Short(dress), ViewParts.Short(text));

        private static List<(string Role, PartLook Look)> Draw(params (string Role, PartLook Look)[] parts) => parts.ToList();

        /// <summary>Khối ngay sau khi tool vẽ lần đầu.</summary>
        private static (List<(PartMark? Mark, PartLook Look)> Seen, PartBook Book) Drawn(List<(string Role, PartLook Look)> made)
        {
            PartPlan plan = ViewParts.Plan(new List<(PartMark?, PartLook)>(), made, null);
            return (made.Select((m, j) => ((PartMark?)plan.Marks[j], m.Look)).ToList(), plan.Book);
        }

        private static readonly List<(string Role, PartLook Look)> Sample = Draw(
            ("truc/1", Look("trục 1 ở 0")), ("bong/1", Look("bong bóng ở 0", text: "1")), (string.Empty, Look("nét tường a")), (string.Empty, Look("nét tường b")));

        [Fact]
        public void Drawing_The_Same_Again_Touches_Nothing()
        {
            (var seen, PartBook book) = Drawn(Sample);

            PartPlan plan = ViewParts.Plan(seen, Sample, book);

            Assert.All(plan.Seen, f => Assert.Equal(PartFate.Keep, f));
            Assert.DoesNotContain(true, plan.Made);
            Assert.Empty(plan.Transfers);
            Assert.Empty(plan.Remarks);
            Assert.Equal(book.DrawnText, plan.Book.DrawnText);
            Assert.Empty(plan.Book.Removed);
        }

        [Fact]
        public void Lines_The_User_Added_Stay_And_New_Tool_Lines_Come_In()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen.Add((null, Look("ghi chú của tôi")));
            List<(string, PartLook)> made = Draw(Sample[0], Sample[1], Sample[2], (string.Empty, Look("nét tường b dời")));

            PartPlan plan = ViewParts.Plan(seen, made, book);

            Assert.Equal(new[] { PartFate.Keep, PartFate.Keep, PartFate.Keep, PartFate.Erase, PartFate.Keep }, plan.Seen); // tường b dời: nét cũ bỏ, nét mới vẽ
            Assert.Equal(new[] { false, false, false, true }, plan.Made);
            Assert.Empty(plan.Book.Removed);
        }

        [Fact]
        public void A_Line_The_User_Erased_Is_Never_Drawn_Again()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen.RemoveAt(2);

            PartPlan plan = ViewParts.Plan(seen, Sample, book);
            Assert.Equal(new[] { false, false, false, false }, plan.Made);
            Assert.Single(plan.Book.Removed);
            Assert.Equal(3, plan.Book.Drawn.Count);

            // Tường mất rồi có lại (U, vẽ lại): vẫn nhớ là người dùng đã xóa nét ấy.
            List<(string, PartLook)> without = Draw(Sample[0], Sample[1], Sample[3]);
            PartPlan gone = ViewParts.Plan(seen, without, plan.Book);
            PartPlan back = ViewParts.Plan(seen, Sample, gone.Book);
            Assert.DoesNotContain(true, back.Made);
            Assert.Equal(plan.Book.RemovedText, back.Book.RemovedText);
        }

        [Fact]
        public void A_Moved_Bubble_Stays_Put_But_Takes_The_New_Name()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen[1] = (seen[1].Mark, Look("bong bóng người dùng dời", text: "1"));
            List<(string, PartLook)> made = Draw(Sample[0], ("bong/1", Look("bong bóng ở 0", text: "1A")), Sample[2], Sample[3]);

            PartPlan plan = ViewParts.Plan(seen, made, book);

            Assert.Equal(PartFate.Keep, plan.Seen[1]);
            Assert.DoesNotContain(true, plan.Made);
            PartTransfer transfer = Assert.Single(plan.Transfers);
            Assert.True(transfer.ToSeen && transfer.Text && !transfer.Dress);
            Assert.Equal((1, 1), (transfer.Seen, transfer.Made));
            Assert.Equal(made[1].Item2.Text, plan.Remarks[1].Written.Text); // lần sau: chữ là của tool, chỗ đứng là của người dùng

            seen[1] = (plan.Remarks[1], Look("bong bóng người dùng dời", text: "1A"));
            PartPlan again = ViewParts.Plan(seen, made, plan.Book);
            Assert.Empty(again.Transfers);
            Assert.Empty(again.Remarks);
            Assert.Equal(PartFate.Keep, again.Seen[1]);
        }

        [Fact]
        public void A_Text_The_User_Typed_Is_Kept_When_The_Name_Changes()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen[1] = (seen[1].Mark, Look("bong bóng ở 0", text: "X"));
            List<(string, PartLook)> made = Draw(Sample[0], ("bong/1", Look("bong bóng ở 500", text: "1A")), Sample[2], Sample[3]);

            PartPlan plan = ViewParts.Plan(seen, made, book);

            // Trục dời: bong bóng mới đúng chỗ, chữ người dùng đã gõ đưa sang.
            Assert.Equal(PartFate.Erase, plan.Seen[1]);
            Assert.True(plan.Made[1]);
            PartTransfer transfer = Assert.Single(plan.Transfers);
            Assert.True(!transfer.ToSeen && transfer.Text && !transfer.Dress);
        }

        [Fact]
        public void A_Recoloured_Axis_Keeps_Its_Colour_When_The_Axis_Moves()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen[0] = (seen[0].Mark, Look("trục 1 ở 0", "màu đỏ"));

            PartPlan same = ViewParts.Plan(seen, Sample, book);
            Assert.Equal(PartFate.Keep, same.Seen[0]);
            Assert.Empty(same.Transfers);

            List<(string, PartLook)> moved = Draw(("truc/1", Look("trục 1 ở 500")), Sample[1], Sample[2], Sample[3]);
            PartPlan plan = ViewParts.Plan(seen, moved, book);
            Assert.Equal(PartFate.Erase, plan.Seen[0]);
            Assert.True(plan.Made[0]);
            PartTransfer transfer = Assert.Single(plan.Transfers);
            Assert.True(!transfer.ToSeen && transfer.Dress && !transfer.Text);

            // Lần sau nữa: thẻ ghi áo của tool nên vẫn biết màu đỏ là của người dùng.
            seen[0] = (plan.Marks[0], Look("trục 1 ở 500", "màu đỏ"));
            Assert.Equal(PartFate.Keep, ViewParts.Plan(seen, moved, plan.Book).Seen[0]);
        }

        [Fact]
        public void New_Layer_From_The_Tool_Reaches_A_Line_The_User_Only_Moved()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen[2] = (seen[2].Mark, Look("nét tường a kéo dài"));
            List<(string, PartLook)> made = Draw(Sample[0], Sample[1], (string.Empty, Look("nét tường a", "layer mới")), Sample[3]);

            PartPlan plan = ViewParts.Plan(seen, made, book);

            Assert.Equal(PartFate.Keep, plan.Seen[2]);
            PartTransfer transfer = Assert.Single(plan.Transfers);
            Assert.True(transfer.ToSeen && transfer.Dress && !transfer.Text);
        }

        [Fact]
        public void An_Edited_Line_Goes_With_Its_Source()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen[2] = (seen[2].Mark, Look("nét tường a kéo dài", "màu đỏ"));
            List<(string, PartLook)> made = Draw(Sample[0], Sample[1], Sample[3]); // tường a đã xóa

            PartPlan plan = ViewParts.Plan(seen, made, book);

            Assert.Equal(PartFate.Erase, plan.Seen[2]);
            Assert.Empty(plan.Book.Removed);
        }

        [Fact]
        public void A_Copy_Made_In_The_Block_Becomes_The_Users_Line_And_Pieces_Of_A_Broken_Line_Stay()
        {
            (var seen, PartBook book) = Drawn(Sample);
            seen.Add((seen[2].Mark, Look("bản chép của nét a"))); // COPY trong BEDIT: thẻ theo sang
            seen[3] = (seen[3].Mark, Look("nửa trái nét b"));
            seen.Add((seen[3].Mark, Look("nửa phải nét b"))); // BREAK

            PartPlan plan = ViewParts.Plan(seen, Sample, book);

            Assert.Equal(new[] { PartFate.Keep, PartFate.Keep, PartFate.Keep, PartFate.Keep, PartFate.Release, PartFate.Keep }, plan.Seen);
            Assert.DoesNotContain(true, plan.Made);
            Assert.Empty(plan.Book.Removed);
        }

        [Fact]
        public void Blocks_From_Before_The_Book_Or_Redrawn_By_An_Older_Version_Are_Replaced()
        {
            var old = Sample.Select(m => ((PartMark?)null, m.Look)).ToList();
            PartPlan first = ViewParts.Plan(old, Sample, null);
            Assert.All(first.Seen, f => Assert.Equal(PartFate.Erase, f));
            Assert.DoesNotContain(false, first.Made);

            PartPlan older = ViewParts.Plan(old, Sample, first.Book); // máy khác, bản cũ vẽ lại: sổ còn, thẻ mất
            Assert.All(older.Seen, f => Assert.Equal(PartFate.Erase, f));
            Assert.DoesNotContain(false, older.Made);
            Assert.Empty(older.Book.Removed);

            // Người dùng xóa hết nét của tool, vẽ hình khác vào: đó là hình của người dùng.
            PartPlan own = ViewParts.Plan(new List<(PartMark?, PartLook)> { (null, Look("hình của tôi")) }, Sample, first.Book);
            Assert.Equal(PartFate.Keep, Assert.Single(own.Seen));
            Assert.DoesNotContain(true, own.Made);
            Assert.Equal(4, own.Book.Removed.Count);
        }

        [Fact]
        public void Same_Lines_Get_Different_Keys_And_Roles_Survive_A_Move()
        {
            List<string> keys = ViewParts.Keys(Draw((string.Empty, Look("a")), (string.Empty, Look("a")), ("dim/1-2", Look("a")), ("dim/1-2", Look("b"))));
            Assert.Equal(4, keys.Distinct().Count());
            Assert.All(keys, k => Assert.Equal(ViewParts.KeyLength, k.Length));
            Assert.Equal(keys[2], ViewParts.Keys(Draw(("dim/1-2", Look("chỗ khác"))))[0]);
        }

        [Fact]
        public void Shape_Ignores_Rounding_Noise()
        {
            Assert.Equal(ViewParts.Shape("Line", new[] { 100.05, 0, -0.0 }), ViewParts.Shape("Line", new[] { 100.05000000001, 1e-9, 0.0 }));
            Assert.Equal(ViewParts.Shape("Line", new[] { 99.95 }), ViewParts.Shape("Line", new[] { 99.9499999999 }));
            Assert.NotEqual(ViewParts.Shape("Line", new[] { 100.0 }), ViewParts.Shape("Line", new[] { 100.2 }));
            Assert.NotEqual(ViewParts.Shape("Line", new[] { 100.0 }), ViewParts.Shape("Circle", new[] { 100.0 }));
        }

        // ---------- Nét đã tô màu đi theo bức tường ----------

        /// <summary>Nét thẳng của tường (không có vai trò, nhận theo hình).</summary>
        private static (string Role, PartLook Look) Wall(double x0, double y0, double x1, double y1, string dress = "tường") =>
            (string.Empty, new PartLook(ViewParts.Shape("Line", new[] { x0, y0, x1, y1 }), ViewParts.Short(dress), string.Empty,
                (new Vector2(Math.Min(x0, x1), Math.Min(y0, y1)), new Vector2(Math.Max(x0, x1), Math.Max(y0, y1)))));

        private static List<(PartMark? Mark, PartLook Look)> Paint(List<(PartMark? Mark, PartLook Look)> seen, int index, string dress = "màu tím")
        {
            seen[index] = (seen[index].Mark, new PartLook(seen[index].Look.Shape, ViewParts.Short(dress), seen[index].Look.Text, seen[index].Look.Box));
            return seen;
        }

        private static readonly List<(string Role, PartLook Look)> TwoWalls = Draw(
            Wall(500, 0, 500, 3200), Wall(600, 0, 600, 3200), Wall(500, 3200, 600, 3200), Wall(4000, 0, 4000, 3200), Wall(4100, 0, 4100, 3200));

        [Theory]
        [InlineData(500, 0, 500, 3500, true)] // tường cao thêm
        [InlineData(500, 1200, 500, 3200, true)] // khoét cửa: còn khúc trên
        [InlineData(502, 0, 502, 3200, true)] // xê dịch vài mm
        [InlineData(500, 3000, 500, 6000, false)] // tường tầng trên, chỉ chạm một đoạn ngắn
        [InlineData(0, 0, 6000, 0, false)] // nét ngang cắt ngang chân tường
        [InlineData(900, 0, 900, 3500, false)]
        public void A_Painted_Wall_Line_Passes_Its_Colour_To_The_Line_That_Continues_It(double x0, double y0, double x1, double y1, bool painted)
        {
            (var seen, PartBook book) = Drawn(TwoWalls);
            Paint(seen, 0);
            List<(string, PartLook)> made = Draw(Wall(x0, y0, x1, y1), TwoWalls[1], TwoWalls[2], TwoWalls[3], TwoWalls[4]);

            PartPlan plan = ViewParts.Plan(seen, made, book);

            Assert.Equal(PartFate.Erase, plan.Seen[0]);
            Assert.True(plan.Made[0]);
            Assert.Equal(painted ? new[] { (0, 0) } : Array.Empty<(int, int)>(), plan.Transfers.Select(t => (t.Seen, t.Made)));
            Assert.All(plan.Transfers, t => Assert.True(!t.ToSeen && t.Dress && !t.Text));
        }

        [Fact]
        public void A_Moved_Wall_Keeps_Its_Painted_Lines_Only_While_The_Cut_Stays()
        {
            (var seen, PartBook book) = Drawn(TwoWalls);
            Paint(seen, 1); // mặt phải của tường trái
            List<(string, PartLook)> made = Draw(Wall(1500, 0, 1500, 3200), Wall(1600, 0, 1600, 3200), Wall(1500, 3200, 1600, 3200), TwoWalls[3], TwoWalls[4]);

            PartTransfer transfer = Assert.Single(ViewParts.Plan(seen, made, book, sameView: true).Transfers);
            Assert.Equal((1, 1), (transfer.Seen, transfer.Made));

            Assert.Empty(ViewParts.Plan(seen, made, book).Transfers); // đường cắt sang chỗ khác: tường khác, không tự tô

            // Tường đó mất, hai tường mới cùng cao hiện ra: không biết cái nào nối tiếp → không tô bừa.
            List<(string, PartLook)> more = Draw(Wall(1500, 0, 1500, 3200), Wall(1600, 0, 1600, 3200), Wall(2500, 0, 2500, 3200), Wall(2600, 0, 2600, 3200), TwoWalls[3], TwoWalls[4]);
            Assert.Empty(ViewParts.Plan(seen, more, book, sameView: true).Transfers);
        }

        [Fact]
        public void Paint_Goes_From_Wall_To_Wall_Not_From_Wall_To_Slab()
        {
            (var seen, PartBook book) = Drawn(TwoWalls);
            Paint(seen, 0);
            List<(string, PartLook)> made = Draw(Wall(500, 0, 500, 3500, "sàn"), TwoWalls[1], TwoWalls[2], TwoWalls[3], TwoWalls[4]);
            Assert.Empty(ViewParts.Plan(seen, made, book, sameView: true).Transfers);

            // Nét chưa ai tô: không có gì để đưa sang.
            (var plain, PartBook same) = Drawn(TwoWalls);
            Assert.Empty(ViewParts.Plan(plain, Draw(Wall(500, 0, 500, 3500)), same, sameView: true).Transfers);
        }

        [Fact]
        public void Lines_Tell_Whether_The_House_Stood_Still_Or_Moved_With_The_Cut()
        {
            string[] seen = { "a", "b", "c" };
            Assert.True(ViewParts.Slid(seen, still: new[] { "x", "y", "c" }, slid: new[] { "a", "b", "z" }));
            Assert.False(ViewParts.Slid(seen, still: new[] { "a", "b", "c" }, slid: new[] { "x", "y", "c" })); // dời cả nhà cùng đường cắt
            Assert.False(ViewParts.Slid(seen, still: new[] { "x" }, slid: new[] { "y" })); // chỗ khác hẳn
        }

        [Fact]
        public void Marks_Tell_Whether_The_Picture_Still_Shows_The_House()
        {
            (var seen, PartBook _) = Drawn(Sample);
            List<PartMark> marks = seen.Select(s => s.Mark!).ToList();

            Assert.True(ViewParts.Any(marks, string.Empty)); // có nét tường
            Assert.True(ViewParts.Any(marks, "truc/1"));
            Assert.False(ViewParts.Any(marks, "truc/2"));
            Assert.False(ViewParts.Any(marks.Take(2), string.Empty)); // chỉ còn trục, bóng trục
        }

        [Fact]
        public void Mark_And_Book_Read_Back_What_Was_Written()
        {
            (var seen, PartBook book) = Drawn(Sample);
            PartMark mark = seen[0].Mark!;
            PartMark read = PartMark.Parse(mark.ToString())!;
            Assert.Equal(mark.Key, read.Key);
            Assert.True(mark.Written.Same(read.Written));
            Assert.Null(PartMark.Parse(null));
            Assert.Null(PartMark.Parse("abc"));

            PartBook stored = PartBookStorage.Serializer.Unwrap(PartBookStorage.Serializer.Wrap(book));
            Assert.Equal(book.Drawn, stored.Drawn);
            Assert.Empty(stored.Removed);
            Assert.True(stored.Shift.IsEqualTo(Vector2.Zero, 0));

            book.Shift = new Vector2(-1500, 0.25);
            Assert.True(PartBookStorage.Serializer.Unwrap(PartBookStorage.Serializer.Wrap(book)).Shift.IsEqualTo(book.Shift, 1e-9));

            var many = new PartBook(Array.Empty<string>(), Enumerable.Range(0, PartBook.MaxRemoved + 5).Select(i => i.ToString("x10")));
            Assert.Equal(PartBook.MaxRemoved, many.Removed.Count);
            Assert.Equal(5.ToString("x10"), many.Removed[0]); // cũ nhất quên trước
        }
    }
}
