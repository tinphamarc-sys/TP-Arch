using System;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class ViewPanelInfoTests
    {
        private static ViewPick Section(string name, Action<ViewPick>? also = null)
        {
            var pick = new ViewPick
            {
                Cut = new SectionCut { SectionId = name, Name = name, Length = 6000 },
                At = new BlockPose(new Vector2(-500, 2000)),
                Section = new SectionView { Id = name, Name = name, StartX = -500, StartY = 2000, EndX = 5500, EndY = 2000 },
            };
            also?.Invoke(pick);
            return pick;
        }

        private static ViewPick Detail(string name, Action<ViewPick>? also = null)
        {
            var pick = new ViewPick
            {
                Callout = new CalloutBoundary { DetailId = name, Name = name, Width = 2000, Height = 1500 },
                At = new BlockPose(new Vector2(1500, 1250)),
                Detail = new DetailView { Id = name, Name = name, Width = 2000, Height = 1500, DetailScale = 25 },
            };
            also?.Invoke(pick);
            return pick;
        }

        private static ViewPanelInfo Of(params ViewPick[] picks) => ViewPanelInfo.Of(picks, 50) ?? throw new InvalidOperationException("không mở bảng");

        [Fact]
        public void One_Section_Shows_Everything_It_Has()
        {
            ViewPanelInfo info = Of(Section("A"));
            Assert.Equal(("Mặt cắt A-A", 1, true, true), (info.Heading, info.Count, info.HasSymbol, info.HasFrame));
            Assert.Equal((50d, true, true, true, true), (info.Scale, info.Solids, info.Axes, info.Levels, info.Dims));
            Assert.Equal((string.Empty, "MẶT CẮT A-A", false), (info.Title, info.Automatic, info.OwnTexts));
            Assert.Equal(6000, info.Figure!.Numbers.Single().Value);
        }

        [Fact]
        public void The_Name_Is_The_One_Written_On_The_Line()
        {
            Assert.Equal("Mặt cắt A-A'", Of(Section("A", p => p.Cut!.Texts[ViewSymbolAttributeTags.CutNameEnd] = "A'")).Heading);
            Assert.Equal("Mặt cắt A-A", Of(Section("A", p => p.Cut!.Texts[ViewSymbolAttributeTags.CutName] = string.Empty)).Heading);
            Assert.Equal("Mặt đứng MĐ1", Of(Section("MĐ1", p => p.Cut!.Kind = p.Section!.Kind = SectionKinds.Elevation)).Heading);
            Assert.Equal("Trích đoạn TĐ1", Of(Detail("TĐ1")).Heading);
        }

        /// <summary>Hình trong bảng quay, lật, dài đúng như đường cắt đang nằm trên bản vẽ.</summary>
        [Fact]
        public void The_Picture_Follows_The_Line_On_The_Drawing()
        {
            Figure plain = Of(Section("A")).Figure!, mirrored = Of(Section("A", p => p.At = new BlockPose(Vector2.Zero, 0, 2, -2))).Figure!;
            Assert.True(Letter(plain).Y > 0 && Letter(mirrored).Y < 0);
            Assert.Equal(12000, mirrored.Numbers.Single().Value!.Value, 6);
            Assert.Equal((3000d, 4500d), Size(Of(Detail("TĐ1", p => p.At = new BlockPose(Vector2.Zero, 1, 1.5, 3))).Figure!));

            static Vector2 Letter(Figure figure) => figure.Labels.First(l => l.Key == ViewFigureKeys.Start).At;
            static (double, double) Size(Figure figure) => (figure.Numbers.First(n => n.Key == ViewFigureKeys.Width).Value!.Value, figure.Numbers.First(n => n.Key == ViewFigureKeys.Height).Value!.Value);
        }

        [Fact]
        public void A_Lost_Half_Is_Known()
        {
            ViewPanelInfo line = Of(Section("A", p => p.Section = null)), picture = Of(Section("A", p => p.Cut = null));
            Assert.Equal((true, false, "Mặt cắt A-A"), (line.HasSymbol, line.HasFrame, line.Heading));
            Assert.Null(line.Scale);
            Assert.Equal((false, true, "Mặt cắt A-A"), (picture.HasSymbol, picture.HasFrame, picture.Heading));
            Assert.False(picture.Figure!.Numbers.Single().Editable);
            Assert.All(picture.Figure.Labels, l => Assert.True(l.Editable));

            ViewPanelInfo area = Of(Detail("TĐ1", p => p.Detail = null)), detail = Of(Detail("TĐ1", p => p.Callout = null));
            Assert.Equal((true, false), (area.HasSymbol, area.HasFrame));
            Assert.Equal((false, true, 25d), (detail.HasSymbol, detail.HasFrame, detail.Scale));
        }

        [Fact]
        public void Several_Show_Only_What_They_Share()
        {
            ViewPanelInfo info = Of(Section("A"), Section("B", p => (p.Section!.Scale, p.Section.HideDims) = (25, true)));
            Assert.Equal(("2 mặt cắt", 2), (info.Heading, info.Count));
            Assert.Null(info.Figure);
            Assert.Null(info.Scale);
            Assert.Null(info.Dims);
            Assert.True(info.Axes);
            Assert.Equal("2 trích đoạn", Of(Detail("TĐ1"), Detail("TĐ2")).Heading);
            ViewPick elevation = Section("MĐ1", p => p.Cut!.Kind = p.Section!.Kind = SectionKinds.Elevation);
            Assert.Equal("2 mặt đứng", Of(elevation, elevation).Heading);
            Assert.Equal("2 mặt cắt, mặt đứng", Of(Section("A"), elevation).Heading);
        }

        /// <summary>Tên gọi trên nút: "Đến đường cắt", "Vẽ mặt đứng", "Áp cho 3 trích đoạn khác".</summary>
        [Fact]
        public void Buttons_Call_Things_By_Their_Name()
        {
            ViewPanelInfo section = Of(Section("A")), detail = Of(Detail("TĐ1")), elevation = Of(Section("MĐ1", p => p.Cut!.Kind = p.Section!.Kind = SectionKinds.Elevation));
            Assert.Equal(("đường cắt", "mặt cắt"), (section.SymbolName, section.FrameName));
            Assert.Equal(("đường nhìn", "mặt đứng"), (elevation.SymbolName, elevation.FrameName));
            Assert.Equal(("vùng trích", "trích đoạn"), (detail.SymbolName, detail.FrameName));
            Assert.Equal("mặt cắt", ViewPanelInfo.NameOf(false, new[] { false, false }));
            Assert.Equal("mặt đứng", ViewPanelInfo.NameOf(false, new[] { true, true }));
            Assert.Equal("mặt cắt, mặt đứng", ViewPanelInfo.NameOf(false, new[] { false, true }));
            Assert.Equal("trích đoạn", ViewPanelInfo.NameOf(true, new[] { false }));
        }

        [Fact]
        public void Nothing_Or_A_Mix_Opens_No_Panel()
        {
            Assert.Null(ViewPanelInfo.Of(Array.Empty<ViewPick>(), 50));
            Assert.Null(ViewPanelInfo.Of(new[] { Section("A"), Detail("TĐ1") }, 50));
            Assert.Null(ViewPanelInfo.Of(new[] { new ViewPick() }, 50));
        }

        [Fact]
        public void Scanned_Plans_Show_Which_Ones_Are_Used()
        {
            ViewPick pick = Section("A", p => p.Section!.PlanIds.Add("t2"));
            ViewPanelInfo info = ViewPanelInfo.Of(new[] { pick }, 50, new[] { ("t1", "Tầng 1"), ("t2", "Tầng 2") })!;
            Assert.Equal(new[] { ("Tầng 1", false), ("Tầng 2", true) }, info.Plans.Select(p => (p.Name, p.On)));
            Assert.Empty(ViewPanelInfo.Of(new[] { Detail("TĐ1") }, 50, new[] { ("t1", "Tầng 1") })!.Plans);
        }

        [Fact]
        public void Typed_Texts_And_Titles_Are_Told_Apart_From_The_Tools_Own()
        {
            ViewPanelInfo info = Of(Section("A", p =>
            {
                p.Section!.Title = "MẶT CẮT QUA BẾP";
                p.Section.Texts[SymbolAttributeTags.Scale] = "NTS";
            }));
            Assert.Equal(("MẶT CẮT QUA BẾP", "MẶT CẮT A-A", true), (info.Title, info.Automatic, info.OwnTexts));
            Assert.Equal("MẶT ĐỨNG TRỤC 1-5", Of(Section("MĐ1", p => p.Automatic = "MẶT ĐỨNG TRỤC 1-5")).Automatic);
        }
    }
}
