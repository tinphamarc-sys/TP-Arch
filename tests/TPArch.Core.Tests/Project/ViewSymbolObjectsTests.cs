using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Đường cắt / khung mặt cắt / khung vùng trích / khung trích đoạn: tên block, mã BIM, áp sửa thuộc tính (ADR-0011, I7b).</summary>
    public class ViewSymbolObjectsTests
    {
        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        [Fact]
        public void Bim_Ids_Of_Cut_And_Callout_Differ_From_Their_Views()
        {
            Assert.NotEqual("s1", SymbolObjects.CutBimId("s1"));
            Assert.NotEqual("d1", SymbolObjects.CalloutBimId("d1"));
            Assert.NotEqual(SymbolObjects.CutBimId("s1"), SymbolObjects.CutBimId("s2"));
            Assert.StartsWith("TPA_DUONG_CAT_", SymbolObjects.BlockName(SymbolObjects.SectionCutPrefix, "s1"));
            Assert.StartsWith("TPA_TRICH_DOAN_", SymbolObjects.BlockName(SymbolObjects.DetailPrefix, "d1"));
        }

        [Fact]
        public void Cut_Name_Edit_At_One_End_Renames()
        {
            var cut = new SectionCut { SectionId = "s1", Name = "A" };

            SymbolSyncResult result = SymbolObjects.ApplyCutName(cut, new[] { Attr(ViewSymbolAttributeTags.CutNameEnd, " B ") });

            Assert.True(result.Changed);
            Assert.Equal("B", cut.Name);
        }

        [Fact]
        public void Cut_Name_Different_At_Two_Ends_Is_Error()
        {
            var cut = new SectionCut { SectionId = "s1", Name = "A" };

            SymbolSyncResult result = SymbolObjects.ApplyCutName(cut,
                new[] { Attr(ViewSymbolAttributeTags.CutName, "B"), Attr(ViewSymbolAttributeTags.CutNameEnd, "C") });

            Assert.False(result.Ok);
            Assert.Equal("A", cut.Name);
        }

        [Fact]
        public void Empty_Callout_Name_Is_Error()
        {
            var callout = new CalloutBoundary { DetailId = "d1", Name = "TĐ1" };

            Assert.False(SymbolObjects.ApplyCalloutName(callout, new[] { Attr(ViewSymbolAttributeTags.CalloutName, " ") }).Ok);
            Assert.Equal("TĐ1", callout.Name);
            Assert.True(SymbolObjects.ApplyCalloutName(callout, new[] { Attr(ViewSymbolAttributeTags.CalloutName, "TĐ5") }).Changed);
            Assert.Equal("TĐ5", callout.Name);
        }

        [Fact]
        public void Section_Title_Typed_Back_To_Automatic_Clears_Override()
        {
            var view = new SectionView { Id = "s1", Name = "A", Title = string.Empty, Scale = 100 };

            SymbolSyncResult result = SymbolObjects.ApplySectionTitle(view,
                new[] { Attr(SymbolAttributeTags.Title, "MẶT CẮT QUA CẦU THANG"), Attr(SymbolAttributeTags.Scale, "TL 1:50") });
            Assert.True(result.Changed);
            Assert.Equal("MẶT CẮT QUA CẦU THANG", view.Title);
            Assert.Equal(50, view.Scale, 6);

            SymbolObjects.ApplySectionTitle(view, new[] { Attr(SymbolAttributeTags.Title, "mặt cắt a-a") });
            Assert.Equal(string.Empty, view.Title);
        }

        [Fact]
        public void Elevation_Title_Typed_Back_To_Axis_Title_Clears_Override()
        {
            var view = new SectionView { Id = "e1", Name = "MĐ1", Title = "MẶT ĐỨNG CHÍNH", Kind = SectionKinds.Elevation };

            SymbolSyncResult result = SymbolObjects.ApplySectionTitle(view, new[] { Attr(SymbolAttributeTags.Title, "Mặt đứng trục 1-5") },
                "MẶT ĐỨNG TRỤC 1-5");

            Assert.True(result.Changed);
            Assert.Equal(string.Empty, view.Title);
        }

        [Fact]
        public void Automatic_Title_Ignores_Override()
        {
            var view = new SectionView { Id = "s1", Name = "A", Title = "RIÊNG" };

            Assert.Equal("MẶT CẮT A-A", SectionRules.AutomaticTitle(view, null));
            Assert.Equal("RIÊNG", view.Title);
        }

        [Fact]
        public void Detail_Bad_Scale_Changes_Nothing()
        {
            var view = new DetailView { Id = "d1", Name = "TĐ1", Title = string.Empty, DetailScale = 20 };

            SymbolSyncResult result = SymbolObjects.ApplyDetailTitle(view,
                new[] { Attr(SymbolAttributeTags.Title, "CHI TIẾT BẬC"), Attr(SymbolAttributeTags.Scale, "TL 2:3") });

            Assert.False(result.Ok);
            Assert.Equal(string.Empty, view.Title);
            Assert.Equal(20, view.DetailScale, 6);

            Assert.True(SymbolObjects.ApplyDetailTitle(view, new[] { Attr(SymbolAttributeTags.Scale, "1:10") }).Changed);
            Assert.Equal(10, view.DetailScale, 6);
        }
    }
}
