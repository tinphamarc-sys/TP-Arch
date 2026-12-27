using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class ViewFrameEditTests
    {
        private static SectionCut Cut(string name = "A") => new SectionCut { SectionId = "s", Name = name, Length = 6000 };

        private static SectionView View(string name = "A") => new SectionView { Id = "s", Name = name, StartX = -500, StartY = 2000, EndX = 5500, EndY = 2000 };

        [Fact]
        public void An_Empty_Patch_Changes_Nothing()
        {
            var patch = new ViewFramePatch();
            Assert.False(patch.TouchesSymbol || patch.TouchesFrame);
            Assert.Null(ViewFramePatch.Shared(new[] { patch }));
            Assert.False(ViewFrameEdits.Apply(patch, Cut()) || ViewFrameEdits.Apply(patch, new CalloutBoundary()) || ViewFrameEdits.Apply(patch, View(), true, 50) || ViewFrameEdits.Apply(patch, new DetailView(), true));
        }

        /// <summary>Gõ một đầu trên hình = gõ chữ trên đường cắt: đầu kia theo, A – A' giữ dấu.</summary>
        [Theory]
        [InlineData("B", null, "B", "B", "B")]
        [InlineData(null, "C", "C", "C", "C")]
        [InlineData(null, "A'", "A", "A", "A'")]
        [InlineData("1", "2", "1", "1", "2")]
        public void Letters_Are_Taken_As_If_Typed_On_The_Drawing(string? start, string? end, string name, string first, string last)
        {
            SectionCut cut = Cut();
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Start = start, End = end }, cut));
            Assert.Equal((name, first, last), (cut.Name, cut.StartText, cut.EndText));
        }

        [Fact]
        public void The_Typed_Length_Is_The_One_Seen_On_The_Drawing()
        {
            SectionCut cut = Cut();
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Length = 9000 }, cut, size: 1.5));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Length = 6000 }, cut, size: 1.5));
            Assert.Equal(4000, cut.Length, 6);
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Length = 3 }, cut));
            Assert.Equal(4000, cut.Length, 6);
        }

        /// <summary>Đường gãy không có một con số dài để gõ.</summary>
        [Fact]
        public void A_Stepped_Line_Keeps_Its_Length()
        {
            SectionCut cut = Cut();
            cut.Path = new List<double> { 0, 0, 3000, 0, 3000, 2000, 6000, 2000 };
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Length = 9000 }, cut));
            Assert.Equal((6000d, 8), (cut.Length, cut.Path.Count));
        }

        [Fact]
        public void Flipping_Twice_Looks_The_Same_Way_Again()
        {
            SectionCut cut = Cut();
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Flip = true }, cut));
            Assert.False(cut.LookLeft);
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Flip = true }, cut));
            Assert.True(cut.LookLeft);
        }

        [Fact]
        public void Giving_The_Letters_Back_To_The_Tool()
        {
            SectionCut cut = Cut();
            SectionView view = View();
            ViewFrameEdits.Apply(new ViewFramePatch { End = string.Empty }, cut);
            view.Texts[SymbolAttributeTags.Scale] = "TL 1:50 (A3)";
            var patch = new ViewFramePatch { ToolTexts = true };
            Assert.Equal(string.Empty, cut.EndText);
            Assert.True(ViewFrameEdits.Apply(patch, cut) && ViewFrameEdits.Apply(patch, view, false, 50));
            Assert.Equal(("A", "A", 0), (cut.StartText, cut.EndText, view.Texts.Count));
            Assert.False(ViewFrameEdits.Apply(patch, cut) || ViewFrameEdits.Apply(patch, view, false, 50));
        }

        [Fact]
        public void A_Callout_Takes_Its_Size_And_Its_Name()
        {
            var callout = new CalloutBoundary { DetailId = "d", Name = "TĐ1", Width = 2000, Height = 1000 };
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Start = "TĐ5", Width = 3000 }, callout, size: 2));
            Assert.Equal(("TĐ5", 1500d, 1000d), (callout.Name, callout.Width, callout.Height));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Height = 4000 }, callout, size: 2));
            Assert.Equal((1500d, 2000d), (callout.Width, callout.Height));
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Width = 0, Height = 5 }, callout));
        }

        /// <summary>Tỷ lệ bằng Cài đặt thì hình đi theo Cài đặt về sau; chữ tỷ lệ gõ riêng nhường cho tỷ lệ mới.</summary>
        [Fact]
        public void A_New_Scale_Replaces_The_Typed_Scale_Text()
        {
            SectionView view = View();
            view.Texts[SymbolAttributeTags.Scale] = "NTS";
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Scale = 25 }, view, false, 50));
            Assert.Equal((25d, 0), (view.Scale, view.Texts.Count));
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Scale = 25 }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Scale = 50 }, view, false, 50));
            Assert.Equal(0, view.Scale);

            var detail = new DetailView { DetailScale = 25 };
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Scale = 10 }, detail, false));
            Assert.Equal(10, detail.DetailScale);
        }

        [Fact]
        public void Layers_Are_Switched_One_By_One()
        {
            SectionView view = View();
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Axes = false }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Solids = false, Levels = false }, view, false, 50));
            Assert.Equal((false, true, true, false), (view.ShowSolids, view.HideAxes, view.HideLevels, view.HideDims));
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Axes = false }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Axes = true, Dims = false }, view, false, 50));
            Assert.Equal((false, true), (view.HideAxes, view.HideDims));

            var detail = new DetailView();
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Axes = false, Dims = false }, detail, false));
            Assert.True(detail.HideAxes && detail.HideDims);
        }

        /// <summary>Tên gõ trống, hoặc gõ đúng tên tool vẫn đặt → về tên tự đặt (đổi ký hiệu là đổi theo).</summary>
        [Fact]
        public void An_Empty_Title_Means_The_Automatic_One()
        {
            SectionView view = View();
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = " MẶT CẮT QUA BẾP " }, view, false, 50));
            Assert.Equal("MẶT CẮT QUA BẾP", view.Title);
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = string.Empty }, view, false, 50));
            Assert.Equal(string.Empty, view.Title);
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Title = "mặt cắt a-a" }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = "MẶT ĐỨNG TRỤC 1-5" }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = "MẶT ĐỨNG TRỤC 1-5" }, view, false, 50, automatic: "MẶT ĐỨNG TRỤC 1-5"));
            Assert.Equal(string.Empty, view.Title);

            view.Texts[SymbolAttributeTags.Title] = string.Empty; // xóa trống tên trên bản vẽ, giờ muốn có lại
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = string.Empty }, view, false, 50));
            Assert.Empty(view.Texts);

            var detail = new DetailView { Name = "TĐ1", Title = "CHI TIẾT CHÂN TƯỜNG" };
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Title = "TRÍCH ĐOẠN TĐ1" }, detail, false));
            Assert.Equal(string.Empty, detail.Title);
        }

        [Fact]
        public void Plans_Are_Switched_One_By_One()
        {
            SectionView view = View();
            view.PlanIds.AddRange(new[] { "t1", "t2" });
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Plan = "t1" }, view, false, 50));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Plan = "t3", PlanOn = true }, view, false, 50));
            Assert.Equal(new[] { "t2", "t3" }, view.PlanIds);
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Plan = "t3", PlanOn = true }, view, false, 50));
        }

        /// <summary>Đường cắt đã xóa: chữ gõ trên hình là tên của chính hình; còn đường cắt thì chữ là của đường cắt.</summary>
        [Fact]
        public void Without_Its_Line_A_Section_Carries_The_Letters_Itself()
        {
            SectionView view = View();
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Start = "B" }, view, alone: false, 50));
            Assert.Equal("A", view.Name);
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Start = "B" }, view, alone: true, 50));
            Assert.Equal(("B", string.Empty), (view.Name, view.NameEnd));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { End = "B'" }, view, alone: true, 50));
            Assert.Equal(("B", "B'"), (view.Name, view.NameEnd));
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Start = "C" }, view, alone: true, 50));
            Assert.Equal(("C", "C'"), (view.Name, view.NameEnd));

            var detail = new DetailView { Name = "TĐ1", Width = 2000, Height = 1000 };
            Assert.True(ViewFrameEdits.Apply(new ViewFramePatch { Start = "TĐ2", Height = 1500 }, detail, alone: true));
            Assert.Equal(("TĐ2", 2000d, 1500d), (detail.Name, detail.Width, detail.Height));
            Assert.False(ViewFrameEdits.Apply(new ViewFramePatch { Start = string.Empty }, detail, alone: true));
        }

        [Fact]
        public void Only_Scale_And_Layers_Spread()
        {
            ViewFramePatch? shared = ViewFramePatch.Shared(new[] { new ViewFramePatch { Start = "B", Length = 4000, Flip = true, Title = "X", Fresh = true, Scale = 25, Dims = false } });
            Assert.NotNull(shared);
            Assert.Equal((25d, false), (shared!.Scale, shared.Dims));
            Assert.False(shared.TouchesSymbol || shared.Title != null || shared.Fresh);
            Assert.Null(ViewFramePatch.Shared(new[] { new ViewFramePatch { Start = "B" } }));
        }

        /// <summary>Tắt rồi bật lại một lớp: chỉ lần bấm cuối lan sang hình khác.</summary>
        [Fact]
        public void The_Last_Edit_Is_The_One_That_Spreads()
        {
            ViewFramePatch? shared = ViewFramePatch.Shared(new[] { new ViewFramePatch { Axes = false, Scale = 100 }, new ViewFramePatch { Axes = true }, new ViewFramePatch { Scale = 50 } });
            Assert.Equal((50d, true), (shared!.Scale, shared.Axes));
            Assert.Null(shared.Dims);
        }
    }
}
