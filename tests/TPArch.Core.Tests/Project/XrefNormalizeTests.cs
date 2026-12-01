using System;
using System.Collections.Generic;
using System.IO;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class XrefNormalizeTests
    {
        [Fact]
        public void Relative_Xref_Path_Resolves_From_The_Host_Folder()
        {
            string host = Path.Combine(Path.GetTempPath(), "du-an", "ABC_HOUSE.dwg");

            Assert.Equal(Path.Combine(Path.GetTempPath(), "du-an", "ABC_MB_T1_XREF.dwg"), XrefNormalize.Resolve(@".\ABC_MB_T1_XREF.dwg", host));
            Assert.Equal(Path.Combine(Path.GetTempPath(), "MB", "T1.dwg"), XrefNormalize.Resolve(@"..\MB\T1.dwg", host));
            Assert.Equal(@"D:\x\T1.dwg", XrefNormalize.Resolve(@"D:\x\T1.dwg", host));
            Assert.Equal(string.Empty, XrefNormalize.Resolve("  ", host));
        }

        [Fact]
        public void Backup_Goes_To_The_Personal_Folder_With_Date_And_Time()
        {
            Assert.Equal(Path.Combine(@"C:\Docs", "TPArch", "Ban goc xref"), XrefNormalize.BackupFolder(@"C:\Docs"));
            Assert.Equal("ABC_MB_T1_XREF_2026-12-01_0930.dwg", XrefNormalize.BackupName(@"D:\a\ABC_MB_T1_XREF.dwg", new DateTime(2026, 12, 1, 9, 30, 0)));
        }

        [Fact]
        public void Entry_Is_Found_By_Xref_Block_Name_And_Survives_Json()
        {
            var settings = new XrefNormalizeSettings();
            XrefNormalizeEntry entry = XrefNormalize.Ensure(settings, "ABC_MB_T1_XREF", @".\ABC_MB_T1_XREF.dwg");
            entry.LevelId = "lv1";
            Assert.True(XrefNormalize.AddLayer(entry.WallLayers, "DPG_A_TƯỜNG"));
            Assert.False(XrefNormalize.AddLayer(entry.WallLayers, "dpg_a_tường"));
            Assert.Same(entry, XrefNormalize.Ensure(settings, "abc_mb_t1_xref", "x"));

            XrefNormalizeSettings copy = XrefNormalize.Serializer.Unwrap(XrefNormalize.Serializer.Wrap(settings));
            XrefNormalizeEntry again = XrefNormalize.Find(copy, "ABC_MB_T1_XREF")!;
            Assert.Equal("lv1", again.LevelId);
            Assert.Equal(new[] { "DPG_A_TƯỜNG" }, again.WallLayers);
            Assert.Contains("TPA_PROJECT", XrefNormalize.CopiedKeys);
            Assert.Contains("TPA_DOORTYPES", XrefNormalize.ReturnedKeys);
        }

        [Fact]
        public void Wall_Type_For_A_Traced_Thickness_Reuses_A_Match_Or_Creates_An_Unplastered_One()
        {
            List<WallType> types = WallTypeRules.Defaults(null);
            int before = types.Count;

            WallType t200 = WallTypeRules.ForThickness(types, 200, out bool created200);
            Assert.False(created200);
            Assert.Equal(200, WallTypeRules.TotalThickness(t200), 3);

            WallType t201 = WallTypeRules.ForThickness(types, 201, out bool created201);
            Assert.True(created201);
            Assert.Equal("T201", t201.Code);
            Assert.Equal(201, WallTypeRules.TotalThickness(t201), 3);
            Assert.Equal(before + 1, types.Count);
            Assert.Same(t201, WallTypeRules.ForThickness(types, 201.3, out bool again));
            Assert.False(again);
        }

        [Fact]
        public void A_Face_Inside_A_Traced_Wall_Is_Covered_And_A_Stray_Line_Is_Not()
        {
            var wall = new TracedWall(new Vector2(0, 100), new Vector2(3000, 100), 200);

            Assert.True(WallTrace.Covered(new[] { wall }, new Segment2(new Vector2(0, 0), new Vector2(3000, 0))));
            Assert.True(WallTrace.Covered(new[] { wall }, new Segment2(new Vector2(0, 0), new Vector2(0, 200)))); // nét đầu tường
            Assert.False(WallTrace.Covered(new[] { wall }, new Segment2(new Vector2(0, 0), new Vector2(0, 900))));
        }
    }
}
