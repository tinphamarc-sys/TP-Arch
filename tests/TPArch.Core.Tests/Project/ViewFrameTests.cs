using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Đường cắt, vùng trích, khung hình sửa tự do bằng AutoCAD: chữ gõ tay, bản chép, kéo đầu / kéo đoạn (AGENTS mục 29, 32, 37).</summary>
    public class ViewFrameTests
    {
        private const string Start = ViewSymbolAttributeTags.CutName;
        private const string End = ViewSymbolAttributeTags.CutNameEnd;

        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static SectionCut Cut(string name, string? start = null, string? end = null)
        {
            var cut = new SectionCut { SectionId = "s1", Name = name };
            if (start != null)
            {
                cut.Texts[Start] = start;
            }

            if (end != null)
            {
                cut.Texts[End] = end;
            }

            return cut;
        }

        // ---------- Chữ ở hai đầu đường cắt ----------

        [Theory]
        [InlineData("A", null, null, "B", null, "B", "B", "B")] // gõ một đầu → cả mặt cắt đổi tên
        [InlineData("A", null, null, null, "B", "B", "B", "B")]
        [InlineData("A", null, null, "1", "1", "1", "1", "1")]
        [InlineData("A", null, null, null, "A'", "A", "A", "A'")] // A – A'
        [InlineData("A", null, null, "A'", null, "A", "A'", "A")]
        [InlineData("A", null, "A'", "B", null, "B", "B", "B'")] // đổi chữ: dấu phẩy đi theo
        [InlineData("A", null, "A'", null, "B", "B", "B", "B")]
        [InlineData("A", null, null, "", null, "A", "", "A")] // xóa trắng một đầu: đầu đó không ghi
        [InlineData("A", "", null, null, "B", "B", "", "B")] // đầu để trống vẫn trống khi đổi tên
        [InlineData("A", null, null, "", "", "A", "", "")]
        [InlineData("A", null, null, "B", "C", "B", "B", "C")] // hai đầu khác nhau
        [InlineData("B", null, "C", "D", null, "D", "D", "C")]
        [InlineData("B", null, "C", null, "B", "B", "B", "B")] // gõ lại cho giống → một tên như cũ
        public void Cut_Letters_Follow_What_The_User_Typed(string name, string? ownStart, string? ownEnd, string? start, string? end, string wanted, string startText, string endText)
        {
            SectionCut cut = Cut(name, ownStart, ownEnd);
            var fields = new List<FieldChange>();
            if (start != null)
            {
                fields.Add(Attr(Start, start));
            }

            if (end != null)
            {
                fields.Add(Attr(End, end));
            }

            SymbolSyncResult result = SymbolObjects.ApplyCutName(cut, fields);

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal((wanted, startText, endText), (cut.Name, cut.StartText, cut.EndText));
            Assert.All(cut.Texts, t => Assert.NotEqual(cut.Name, t.Value)); // chỉ nhớ chữ khác chữ tool
        }

        [Theory]
        [InlineData("A", null, null, "MẶT CẮT A-A")]
        [InlineData("A", null, "A'", "MẶT CẮT A-A'")]
        [InlineData("A", "A'", null, "MẶT CẮT A'-A")]
        [InlineData("A", "", null, "MẶT CẮT A-A")] // đầu không ghi chữ: tên hình như cũ
        [InlineData("A", "", "", "MẶT CẮT A-A")]
        [InlineData("B", null, "C", "MẶT CẮT B-C")]
        public void Section_Title_Shows_The_Letters_Of_The_Cut(string name, string? start, string? end, string title)
        {
            var view = new SectionView { Id = "s1", Name = "X", NameEnd = "Y" };

            view.TakeName(Cut(name, start, end));

            Assert.Equal(title, SectionRules.Title(view));
        }

        [Fact]
        public void Untouched_Letters_Change_Nothing()
        {
            SectionCut cut = Cut("A", null, "A'");

            Assert.False(SymbolObjects.ApplyCutName(cut, Array.Empty<FieldChange>()).Changed);
            Assert.False(SymbolObjects.ApplyCutName(cut, new[] { Attr("SO_BAN_VE", "KT-05") }).Changed);
            Assert.Equal("A'", cut.EndText);
        }

        // ---------- Chữ dưới khung ----------

        [Fact]
        public void Scale_The_Tool_Cannot_Read_Stays_As_Typed()
        {
            var view = new SectionView { Id = "s1", Name = "A", Scale = 50 };

            SymbolSyncResult result = SymbolObjects.ApplySectionTitle(view, new[] { Attr(SymbolAttributeTags.Title, "MẶT CẮT THANG"), Attr(SymbolAttributeTags.Scale, "TL 1:50 (A3)") });

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal(("MẶT CẮT THANG", 50d, "TL 1:50 (A3)"), (view.Title, view.Scale, view.Texts[SymbolAttributeTags.Scale]));
            Dictionary<string, string> shown = ViewTexts.Apply(
                new Dictionary<string, string> { [SymbolAttributeTags.Title] = "MẶT CẮT THANG", [SymbolAttributeTags.Scale] = "TL 1:50" }, view.Texts);
            Assert.Equal("TL 1:50 (A3)", shown[SymbolAttributeTags.Scale]);

            Assert.True(SymbolObjects.ApplySectionTitle(view, new[] { Attr(SymbolAttributeTags.Scale, "1/25") }).Changed); // gõ lại đọc được → tool ghi lại
            Assert.Equal(25, view.Scale);
            Assert.Empty(view.Texts);
        }

        [Fact]
        public void Blank_Title_Stays_Blank_And_The_Next_Real_Title_Wins()
        {
            var view = new DetailView { Id = "d1", Name = "TĐ1", DetailScale = 20 };

            Assert.True(SymbolObjects.ApplyDetailTitle(view, new[] { Attr(SymbolAttributeTags.Title, " ") }).Changed);
            Assert.Equal((string.Empty, string.Empty), (view.Title, view.Texts[SymbolAttributeTags.Title]));
            Assert.False(SymbolObjects.ApplyDetailTitle(view, new[] { Attr(SymbolAttributeTags.Title, string.Empty) }).Changed);

            Assert.True(SymbolObjects.ApplyDetailTitle(view, new[] { Attr(SymbolAttributeTags.Title, "trích đoạn tđ1") }).Changed); // đúng tên tự đặt → chữ của tool
            Assert.Equal(string.Empty, view.Title);
            Assert.Empty(view.Texts);
        }

        [Fact]
        public void Own_Texts_Survive_Saving()
        {
            SectionCut cut = SectionStorage.Cuts.Unwrap(SectionStorage.Cuts.Wrap(Cut("A", null, "A'")));
            var view = new SectionView { Id = "s2", CutId = "s1", NameEnd = "A'", HideDims = true };
            view.Texts[SymbolAttributeTags.Scale] = "NTS";
            SectionView read = SectionStorage.Sections.Unwrap(SectionStorage.Sections.Wrap(view));
            CalloutBoundary callout = DetailStorage.Callouts.Unwrap(DetailStorage.Callouts.Wrap(new CalloutBoundary { DetailId = "d1", Name = "TĐ1", Texts = { [ViewSymbolAttributeTags.CalloutName] = string.Empty } }));

            Assert.Equal("A'", cut.EndText);
            Assert.Equal(("s1", "A'", true, false, "NTS"), (read.CutKey, read.NameEnd, read.HideDims, read.HideAxes, read.Texts[SymbolAttributeTags.Scale]));
            Assert.Equal(string.Empty, callout.Texts[ViewSymbolAttributeTags.CalloutName]);
            Assert.Equal("d9", new DetailView { Id = "d9" }.BoundaryKey);
        }

        // ---------- Bản chép ----------

        [Fact]
        public void Copying_Cut_And_Frame_Together_Makes_New_Pairs_Per_Pass()
        {
            var cuts = new[] { new ViewCopy(20, "s1"), new ViewCopy(10, "s1"), new ViewCopy(11, "s2") };
            var frames = new[] { new ViewCopy(12, "s1"), new ViewCopy(22, "s1"), new ViewCopy(13, "s9", "s2"), new ViewCopy(14, "s3") };

            Dictionary<long, long> pairs = ViewCopies.Pair(cuts, frames);

            Assert.Equal(new Dictionary<long, long> { [12] = 10, [22] = 20, [13] = 11 }, pairs); // khung s3 chép một mình: không có đường cắt đi cùng
        }

        [Fact]
        public void Two_Frames_Of_One_Cut_Follow_The_Copied_Cut()
        {
            Dictionary<long, long> pairs = ViewCopies.Pair(new[] { new ViewCopy(10, "s1") }, new[] { new ViewCopy(11, "s1"), new ViewCopy(12, "s7", "s1"), new ViewCopy(15, "s1") });

            Assert.Equal(new Dictionary<long, long> { [11] = 10, [12] = 10 }, pairs); // bản chép thứ hai của khung không còn đường cắt nào
        }

        // ---------- Kéo đường cắt ----------

        [Fact]
        public void Pulling_One_End_Turns_And_Lengthens_A_Straight_Cut()
        {
            var path = new[] { new Vector2(0, 0), new Vector2(6000, 0) };

            List<Vector2> pulled = CutShape.Pull(path, new[] { 1 }, new Vector2(0, 6000))!;
            BlockPose pose = CutShape.Pose(pulled, new BlockPose(Vector2.Zero, 0, 3, -2));

            Assert.Equal(new[] { new Vector2(0, 0), new Vector2(6000, 6000) }, pulled);
            Assert.Equal(Math.PI / 4, pose.Turn, 9);
            Assert.True(pose.Mirrored); // vẫn nhìn về phía cũ
            Assert.Equal((2d, -2d), (Math.Round(pose.ScaleX, 9), Math.Round(pose.ScaleY, 9))); // cỡ chữ như trước, không méo theo chiều dài
            Assert.Null(CutShape.Pull(path, new[] { 1 }, new Vector2(-5995, 0)));
            Assert.Equal(new[] { new Vector2(5, 7), new Vector2(6005, 7) }, CutShape.Pull(path, new[] { 0, 1 }, new Vector2(5, 7)));
        }

        /// <summary>Đường gãy: (0,0) → (4000,0) → (4000,2000) → (9000,2000).</summary>
        private static readonly Vector2[] Stepped = { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2000), new Vector2(9000, 2000) };

        private static string Text(IEnumerable<Vector2>? path) => path is null ? "không nhận" : string.Join(" ", path.Select(p => $"{Math.Round(p.X)},{Math.Round(p.Y)}"));

        [Theory]
        [InlineData(0, 500, 900, "0,900 4000,900 4000,2000 9000,2000")] // đoạn cắt đầu: chỉ lên / xuống
        [InlineData(1, 500, 900, "0,0 4500,0 4500,2000 9000,2000")] // chỗ gãy: chỉ trái / phải
        [InlineData(2, 0, -3000, "0,0 4000,0 4000,-1000 9000,-1000")] // gãy sang phía kia cũng được
        [InlineData(2, 0, -2000, "0,0 9000,0")] // kéo cho thẳng hàng → hết gãy
        [InlineData(1, 5500, 0, "không nhận")] // đoạn cuối quay ngược
        public void Pulling_The_Middle_Of_A_Segment_Moves_It_Across(int segment, double x, double y, string wanted) =>
            Assert.Equal(wanted, Text(CutShape.PullSegment(Stepped, segment, new Vector2(x, y))));

        [Theory]
        [InlineData(new[] { 0 }, -500, 300, "-500,300 4000,300 4000,2000 9000,2000")] // đầu: dài thêm, cả đoạn đầu trượt ngang
        [InlineData(new[] { 3 }, 700, 0, "0,0 4000,0 4000,2000 9700,2000")]
        [InlineData(new[] { 1 }, 300, 200, "0,200 4300,200 4300,2000 9000,2000")] // góc gãy: hai đoạn bên vẫn vuông
        [InlineData(new[] { 2, 3 }, 100, 50, "0,0 4100,0 4100,2050 9100,2050")] // STRETCH bắt nửa sau
        [InlineData(new[] { 0, 1, 2, 3 }, 10, 20, "10,20 4010,20 4010,2020 9010,2020")]
        [InlineData(new[] { 3 }, -5000, 0, "không nhận")]
        public void Pulled_Corners_Keep_The_Stepped_Cut_Square(int[] moved, double x, double y, string wanted) =>
            Assert.Equal(wanted, Text(CutShape.Pull(Stepped, moved, new Vector2(x, y))));
    
        private static BlockPose Mirror(BlockPose pose, bool vertical, double at)
        {
            Vector2 M(Vector2 p) => vertical ? new Vector2((2 * at) - p.X, p.Y) : new Vector2(p.X, (2 * at) - p.Y);
            Vector2 D(Vector2 v) => vertical ? new Vector2(-v.X, v.Y) : new Vector2(v.X, -v.Y);
            return new BlockPose(M(pose.At), D(pose.X), D(pose.Y));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Frame_Mirrored_With_Its_Cut_Turns_Upright_In_The_Same_Place(bool vertical)
        {
            var cut = new BlockPose(new Vector2(0, 2000));
            var frame = new BlockPose(new Vector2(9000, 0));
            var middle = new Vector2(3000, 1500);
            BlockPose cutAfter = Mirror(cut, vertical, 20000), frameAfter = Mirror(frame, vertical, 20000);

            BlockPose? settled = FrameFollow.Settle(cut, cutAfter, frame, frameAfter, middle);

            Assert.NotNull(settled);
            Assert.False(settled!.Value.Mirrored);
            Assert.Equal(1, settled.Value.X.X, 9); // đứng thẳng, không lộn đầu
            Assert.True(settled.Value.Apply(middle).IsEqualTo(frameAfter.Apply(middle), 1e-6)); // hình ở nguyên chỗ đang thấy
        }

        [Fact]
        public void Frame_Mirrored_Or_Scaled_Alone_Is_Left_As_The_User_Made_It()
        {
            var cut = new BlockPose(new Vector2(0, 2000));
            var frame = new BlockPose(new Vector2(9000, 0));
            Assert.Null(FrameFollow.Settle(cut, cut, frame, Mirror(frame, true, 5000), Vector2.Zero));
            Assert.Null(FrameFollow.Settle(cut, cut, frame, new BlockPose(frame.At, 0.3, 2, 2), Vector2.Zero));
            Assert.Null(FrameFollow.Settle(cut, Mirror(cut, true, 5000), frame, frame, Vector2.Zero));
            Assert.Null(FrameFollow.Settle(cut, new BlockPose(cut.At, 0, 3, 3), frame, new BlockPose(frame.At, 0, 2, 2), Vector2.Zero)); // hai lần phóng khác nhau
        }

        [Fact]
        public void Frame_Scaled_With_Its_Cut_Does_Not_Grow_Twice()
        {
            var cut = new BlockPose(new Vector2(0, 2000));
            var frame = new BlockPose(new Vector2(9000, 0), 0, 2, 2); // người dùng đã phóng 2 lần từ trước
            BlockPose? settled = FrameFollow.Settle(cut, new BlockPose(new Vector2(0, 6000), 0, 3, 3), frame, new BlockPose(new Vector2(27000, 0), 0, 6, 6), Vector2.Zero);

            Assert.NotNull(settled);
            Assert.Equal(2, settled!.Value.Size, 6);
            Assert.True(settled.Value.At.IsEqualTo(new Vector2(27000, 0), 1e-9));
        }

        [Theory]
        [InlineData(-1500, 0, 6000, 0, true, 1500)] // kéo dài ở đầu, nhìn trái: tường lùi vào trong khối
        [InlineData(0, 0, 7500, 0, true, 0)] // kéo dài ở cuối
        [InlineData(0, 0, 7500, 0, false, 1500)] // nhìn phải: hình lật, kéo cuối mới là kéo mép trái
        [InlineData(-1500, 0, 6000, 0, false, 0)]
        [InlineData(300, 0, 6300, 0, true, -300)] // dời dọc chính nó
        [InlineData(300, 0, 6300, 0, false, 300)]
        [InlineData(300, 900, 6300, 900, true, -300)] // dời chéo: chỉ tính phần dọc
        [InlineData(0, 900, 6000, 900, true, 0)]
        [InlineData(0, 0, 6000, 200, true, 0)] // xoay
        [InlineData(6000, 0, 0, 0, true, 0)] // quay đầu
        [InlineData(100, 0, 100, 0, true, 0)]
        public void House_In_The_Section_Slides_By_What_The_Cut_Moved_Along_Itself(double x0, double y0, double x1, double y1, bool lookLeft, double wanted)
        {
            var before = new CutLine(new Vector2(0, 0), new Vector2(6000, 0), lookLeft);
            Vector2 slide = FrameSlide.Section(before, new CutLine(new Vector2(x0, y0), new Vector2(x1, y1), lookLeft));
            Assert.True(slide.IsEqualTo(new Vector2(wanted, 0), 1e-9), slide.ToString());
            Assert.True(FrameSlide.Section(before, new CutLine(new Vector2(x0, y0), new Vector2(x1, y1), !lookLeft)).IsEqualTo(Vector2.Zero, 0)); // đổi phía nhìn: hình khác
        }

        [Theory]
        [InlineData(500, 0, 3000, 1500, 0, -2000, 0)] // kéo cạnh phải ra 1000
        [InlineData(-500, 0, 3000, 1500, 0, 2000, 0)] // kéo cạnh trái
        [InlineData(500, 500, 3000, 2500, 0, -2000, -2000)] // kéo góc
        [InlineData(500, 0, 2000, 1500, 0, 0, 0)] // dời cả vùng
        [InlineData(0, 0, 4000, 3000, 0, 0, 0)] // phóng quanh tâm
        [InlineData(3000, 2000, 4000, 3000, 0, 0, 0)] // phóng quanh chỗ khác
        [InlineData(500, 0, 3000, 1500, 0.2, 0, 0)] // xoay
        public void Pulled_Edge_Of_A_Callout_Leaves_The_Picture_Where_It_Is(double x, double y, double width, double height, double turn, double wantedX, double wantedY)
        {
            var at = new Vector2(1000, 1000);
            var before = (at, 0.0, 2000.0, 1500.0);
            Assert.True(FrameSlide.Detail(before, (at + new Vector2(x, y), turn, width, height), 4).IsEqualTo(new Vector2(wantedX, wantedY), 1e-9));
            Assert.False(FrameSlide.Same(before, (at + new Vector2(x, y), turn, width, height)));
            Assert.True(FrameSlide.Same(before, (at, 2 * Math.PI, 2000.0, 1500.0 + 1e-9)));

            // Vùng trích đang xoay: kéo cạnh theo hướng của nó.
            Vector2 u = Angles.Direction(0.7), v = u.PerpendicularLeft();
            Assert.True(FrameSlide.Detail((at, 0.7, 2000, 1500), (at + (u * x) + (v * y), 0.7 + turn, width, height), 4).IsEqualTo(new Vector2(wantedX, wantedY), 1e-6));
        }

        [Fact]
        public void Section_Remembers_The_Line_It_Was_Drawn_From()
        {
            var view = new SectionView();
            view.SetPath(Steps);
            CutLine drawn = view.Line;
            view.SetPath(new[] { new Vector2(0, 0), new Vector2(1000, 0) });
            Assert.False(drawn.Near(view.Line));
            Assert.Empty(view.Path);

            view.Line = drawn;
            Assert.True(drawn.Near(view.Line));
            Assert.Equal(Steps, view.PathPoints);
            Assert.False(drawn.Near(new CutLine(drawn.Start, drawn.End, !drawn.LookLeft, drawn.Path)));
            Assert.False(drawn.Near(new CutLine(drawn.Start, drawn.End, drawn.LookLeft)));
        }

        private static readonly Vector2[] Steps = { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(2000, 1000), new Vector2(5000, 1000) };

        private static SectionCut SteppedCut() => new SectionCut { Path = Steps.SelectMany(p => new[] { p.X, p.Y }).ToList(), Length = 5000 };

        [Theory]
        [InlineData(1, 1.5, 1, 9000)]
        [InlineData(2, 3, 2, 9000)] // ký hiệu người dùng đã phóng gấp đôi: chữ giữ cỡ đó
        [InlineData(1, 0.5, -1, 3000)] // đang lật
        public void Stretched_Straight_Cut_Takes_Its_New_Length_And_Keeps_Its_Letter_Size(double size, double x, double y, double length)
        {
            var cut = new SectionCut { Length = 6000 };
            BlockPose? pose = CutShape.Take(cut, new BlockPose(new Vector2(-500, 2000), 0.3, x, y), new[] { new Vector2(0, 0), new Vector2(6000, 0) });

            Assert.NotNull(pose);
            Assert.Equal(length, cut.Length, 6);
            Assert.Empty(cut.Path);
            Assert.True(pose!.Value.Near(new BlockPose(new Vector2(-500, 2000), 0.3, size, y < 0 ? -size : size)));
        }

        [Fact]
        public void Stretched_Stepped_Cut_Grows_Along_Its_First_Leg_Only()
        {
            SectionCut cut = SteppedCut();
            BlockPose? pose = CutShape.Take(cut, new BlockPose(new Vector2(100, 200), 0, 2, 1), null);

            Assert.Equal(1, pose!.Value.Size, 9);
            Assert.Equal(new double[] { 0, 0, 4000, 0, 4000, 1000, 10000, 1000 }, cut.Path.Select(v => Math.Round(v, 6)));
            Assert.Equal(10000, cut.Length, 6);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Pulled_Vertices_Of_A_Stepped_Cut_Become_Its_Path(bool mirrored)
        {
            SectionCut cut = SteppedCut();
            var seen = new BlockPose(new Vector2(100, 200), 0, 2, mirrored ? -2 : 2);
            var drawn = new[] { new Vector2(-300, 400), new Vector2(2000, 400), new Vector2(2000, 1000), new Vector2(5000, 1000) }; // đoạn đầu dời lên 400, dài thêm 300
            BlockPose? pose = CutShape.Take(cut, seen, drawn);

            Assert.NotNull(pose);
            Assert.True(pose!.Value.Near(new BlockPose(seen.Apply(drawn[0]), 0, 2, mirrored ? -2 : 2)));
            Assert.Equal(new double[] { 0, 0, 2300, 0, 2300, 600, 5300, 600 }, cut.Path.Select(v => Math.Round(v, 6)));
            Assert.All(drawn.Zip(cut.LocalPath, (was, now) => seen.Apply(was).DistanceTo(pose.Value.Apply(now))), d => Assert.True(d < 1e-6)); // đường trên mặt bằng không nhúc nhích
        }

        [Fact]
        public void Stepped_Cut_Pulled_Flat_Becomes_A_Straight_One()
        {
            SectionCut cut = SteppedCut();
            CutShape.Take(cut, new BlockPose(Vector2.Zero), new[] { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(5000, 0) });

            Assert.Empty(cut.LocalPath);
            Assert.Equal(5000, cut.Length, 6);
        }

        [Fact]
        public void Scaled_Or_Untouched_Cut_Has_Nothing_To_Take()
        {
            SectionCut cut = SteppedCut();
            Assert.Null(CutShape.Take(cut, new BlockPose(new Vector2(5, 5), 1, 3, -3), Steps)); // SCALE, MIRROR, ROTATE
            Assert.Null(CutShape.Take(cut, new BlockPose(Vector2.Zero), null));
            Assert.Equal(5000, cut.Length);
        }

        [Fact]
        public void Pulled_Edge_And_Corner_Of_A_Callout_Change_Its_Size_Not_Its_Letter()
        {
            var callout = new CalloutBoundary { Width = 2000, Height = 1000 };
            var before = new BlockPose(new Vector2(1000, 1000), 0, 2, 2);
            BlockPose? pose = CalloutShape.Take(callout, new BlockPose(new Vector2(2000, 1000), 0, 3, 2), before, pulled: true, null); // cạnh phải kéo ra 2000

            Assert.Equal((3000.0, 1000.0), (Math.Round(callout.Width, 6), Math.Round(callout.Height, 6)));
            Assert.True(pose!.Value.Near(new BlockPose(new Vector2(2000, 1000), 0, 2, 2)));

            pose = CalloutShape.Take(callout, new BlockPose(new Vector2(0, 0), 0, 4, -4), before, pulled: true, null); // kéo góc, hai chiều cùng gấp đôi
            Assert.Equal((6000.0, 2000.0), (Math.Round(callout.Width, 6), Math.Round(callout.Height, 6)));
            Assert.True(pose!.Value.Near(new BlockPose(new Vector2(0, 0), 0, 2, -2)));
        }

        [Fact]
        public void Scaled_Callout_Keeps_The_Scale_And_A_Redrawn_Box_Moves_The_Centre()
        {
            var callout = new CalloutBoundary { Width = 2000, Height = 1000 };
            var before = new BlockPose(new Vector2(1000, 1000));
            Assert.Null(CalloutShape.Take(callout, new BlockPose(new Vector2(0, 0), 0.5, 4, 4), before, pulled: false, CalloutShape.Local(callout)));
            Assert.Null(CalloutShape.Take(callout, before, before, pulled: true, CalloutShape.Local(callout)));

            BlockPose? pose = CalloutShape.Take(callout, before, before, pulled: false, (new Vector2(-1000, -500), new Vector2(3000, 500))); // kéo cạnh phải khi mở khối
            Assert.Equal((4000.0, 1000.0), (callout.Width, callout.Height));
            Assert.True(pose!.Value.Near(new BlockPose(new Vector2(2000, 1000))));
        }

        [Fact]
        public void Detail_Of_A_Mirrored_Boundary_Reads_The_Right_Way()
        {
            var boundary = new BlockPose(new Vector2(100, 100));
            Assert.Equal(0, FrameFollow.Angle(Mirror(boundary, true, 500)), 9);
            Assert.Equal(0, FrameFollow.Angle(Mirror(boundary, false, 500)), 9);
            Assert.Equal(Math.PI, FrameFollow.Angle(new BlockPose(boundary.At, Math.PI)), 9); // người dùng xoay vùng trích 180°: hình xoay theo
            Assert.Equal(0.3, FrameFollow.Angle(new BlockPose(boundary.At, 0.3)), 9);
        }

        [Fact]
        public void A_Detail_Takes_Back_The_Region_It_Was_Drawn_From()
        {
            var view = new DetailView { CenterX = 1500, CenterY = 1250, Width = 2000, Height = 1500 };
            (Vector2 Center, double Angle, double Width, double Height) drawn = view.Region;
            view.CenterX = 90000;
            view.Angle = 0.5;
            view.Width = 10;

            view.Region = drawn;

            Assert.True(FrameSlide.Same(drawn, view.Region));
            Assert.Equal(new Vector2(1500, 1250), view.Center);
        }
    }
}
