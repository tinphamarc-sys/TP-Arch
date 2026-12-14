using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Nối mã hai chiều cửa xref ↔ cửa kéo ra ở file tổng (14/12 — spec walls/door-views.md "Kéo cửa từ mọi nơi").</summary>
    public class XrefDoorLinksTests
    {
        private static DoorType Type(string id = "t1", string code = "D1") =>
            new DoorType { Id = id, Code = code, Symbol = DoorSymbol.Door1, Width = 900, Height = 2200, SillHeight = 0 };

        private static WallOpening Door(string typeId = "t1", string code = "D1", double height = 2200)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Id = "o1";
            opening.TypeId = typeId;
            opening.Name = code;
            opening.Symbol = DoorSymbol.Door1;
            opening.Width = 900;
            opening.Height = height;
            opening.SillHeight = 0;
            return opening;
        }

        private static DoorSample Sample(double width) => new DoorSample
        {
            View = DoorViewKind.Elevation,
            Width = width,
            Height = 2200,
            Shapes = new List<DoorSampleShape> { new DoorSampleShape { Loops = new List<List<double>> { new List<double> { 0, 0, width, 0, width, 2200 } } } },
        };

        [Fact]
        public void Resolve_OwnDoor_HasNoType()
        {
            var types = new List<DoorType> { Type() };

            Assert.Null(XrefDoorLinks.Resolve(Door(typeId: string.Empty), types, out bool changed));
            Assert.False(changed);
            Assert.Single(types);
        }

        [Fact]
        public void Resolve_SameTypeId_SameValues_KeepsHostType()
        {
            DoorType host = Type();
            var types = new List<DoorType> { host };

            DoorType? result = XrefDoorLinks.Resolve(Door(), types, out bool changed);

            Assert.Same(host, result);
            Assert.False(changed);
        }

        [Fact]
        public void Resolve_SameTypeId_XrefEditedElsewhere_PullsValuesKeepsCode()
        {
            DoorType host = Type(code: "D1");
            var types = new List<DoorType> { host };
            WallOpening door = Door(code: "XX", height: 2400);
            door.Style.SetSample(DoorViewKind.Elevation, Sample(900));

            DoorType? result = XrefDoorLinks.Resolve(door, types, out bool changed);

            Assert.Same(host, result);
            Assert.True(changed);
            Assert.Equal(2400, host.Height);
            Assert.NotNull(host.Style.Sample(DoorViewKind.Elevation));
            Assert.Equal("D1", host.Code); // tên mã của file tổng giữ nguyên
        }

        [Fact]
        public void Resolve_NewType_CopiesWithSameTypeId()
        {
            var types = new List<DoorType> { Type("t9", "S1") };
            WallOpening door = Door(typeId: "x7", code: "D5", height: 2100);
            door.Style.SetSample(DoorViewKind.Elevation, Sample(900));

            DoorType? result = XrefDoorLinks.Resolve(door, types, out bool changed);

            Assert.NotNull(result);
            Assert.True(changed);
            Assert.Equal(2, types.Count);
            Assert.Equal("x7", result!.Id);
            Assert.Equal("D5", result.Code);
            Assert.Equal(2100, result.Height);
            Assert.NotNull(result.Style.Sample(DoorViewKind.Elevation));
            Assert.False(XrefDoorLinks.Differs(result, door));
        }

        [Fact]
        public void Resolve_CodeTakenByOtherType_UsesThatTypeWithoutDuplicatingCode()
        {
            DoorType host = Type("t1", "D5");
            var types = new List<DoorType> { host };

            DoorType? result = XrefDoorLinks.Resolve(Door(typeId: "x7", code: "d5"), types, out bool changed);

            Assert.Same(host, result);
            Assert.False(changed);
            Assert.Single(types);
        }

        [Fact]
        public void Differs_ZeroWidthType_IgnoresWidth()
        {
            DoorType type = Type();
            type.Width = 0;
            WallOpening door = Door();
            door.Width = 1200;

            Assert.False(XrefDoorLinks.Differs(type, door));
        }

        [Fact]
        public void RecordTypeChanges_ChangedType_RecordsSharedEditForXrefsUsingIt()
        {
            var normalize = new XrefNormalizeSettings();
            DoorType before = Type();
            DoorType after = before.Clone();
            after.Height = 2400;
            after.Style.SetSample(DoorViewKind.Elevation, Sample(900));
            var xrefs = new List<(string, string, ICollection<string>)>
            {
                ("MB-T1", @"C:\a\mb.dwg", new HashSet<string> { "t1" }),
                ("MB-T2", @"C:\a\mb2.dwg", new HashSet<string> { "t2" }),
            };

            int recorded = XrefDoorLinks.RecordTypeChanges(normalize, xrefs, new[] { before }, new[] { after });

            Assert.Equal(1, recorded);
            XrefNormalizeEntry entry = Assert.Single(normalize.Entries);
            Assert.Equal("MB-T1", entry.Block);
            XrefDoorEdit edit = Assert.Single(entry.DoorEdits);
            Assert.Equal(string.Empty, edit.OpeningId);
            Assert.Equal("t1", edit.TypeId);
            Assert.Equal(2400, edit.Height);
            Assert.NotNull(edit.Style?.Sample(DoorViewKind.Elevation));

            // Áp lên cửa xref cùng kiểu → cửa theo kiểu mới (bộ đọc xref áp khi đọc, Cập nhật xref ghi vào file).
            WallOpening door = Door();
            Assert.True(XrefDoorEdits.Apply(entry.DoorEdits, door));
            Assert.Equal(2400, door.Height);
        }

        [Fact]
        public void RecordTypeChanges_SameTwice_MergesIntoOneEdit()
        {
            var normalize = new XrefNormalizeSettings();
            DoorType v1 = Type();
            DoorType v2 = v1.Clone();
            v2.Height = 2300;
            DoorType v3 = v2.Clone();
            v3.SillHeight = 100;
            var xrefs = new List<(string, string, ICollection<string>)> { ("MB", "mb.dwg", new HashSet<string> { "t1" }) };

            XrefDoorLinks.RecordTypeChanges(normalize, xrefs, new[] { v1 }, new[] { v2 });
            XrefDoorLinks.RecordTypeChanges(normalize, xrefs, new[] { v2 }, new[] { v3 });

            XrefDoorEdit edit = Assert.Single(Assert.Single(normalize.Entries).DoorEdits);
            Assert.Equal(2300, edit.Height);
            Assert.Equal(100, edit.Sill);
        }

        [Fact]
        public void RecordTypeChanges_OnlyChangedFields_XrefKeepsItsOtherValues()
        {
            var normalize = new XrefNormalizeSettings();
            DoorType before = Type();
            before.Style.SetSample(DoorViewKind.Elevation, Sample(900));
            DoorType after = before.Clone();
            after.Height = 2300;
            var xrefs = new List<(string, string, ICollection<string>)> { ("MB", "mb.dwg", new HashSet<string> { "t1" }) };

            XrefDoorLinks.RecordTypeChanges(normalize, xrefs, new[] { before }, new[] { after });

            XrefDoorEdit edit = Assert.Single(Assert.Single(normalize.Entries).DoorEdits);
            Assert.Equal(2300, edit.Height);
            Assert.Null(edit.Width);
            Assert.Null(edit.Style);
            Assert.Null(edit.Code);

            // Cửa xref rộng 800 (khác file tổng 900) — chỉ cao đổi, rộng giữ.
            WallOpening door = Door();
            door.Width = 800;
            Assert.True(XrefDoorEdits.Apply(Assert.Single(normalize.Entries).DoorEdits, door));
            Assert.Equal(2300, door.Height);
            Assert.Equal(800, door.Width);
        }

        [Fact]
        public void Changes_NothingXrefCarries_ReturnsNull()
        {
            DoorType type = Type();
            Assert.Null(XrefDoorLinks.Changes(type, type.Clone()));
        }

        [Fact]
        public void RecordTypeChanges_UnchangedOrNewOrUnused_RecordsNothing()
        {
            var normalize = new XrefNormalizeSettings();
            DoorType same = Type();
            DoorType added = Type("t2", "D2");
            DoorType unused = Type("t3", "D3");
            DoorType unusedAfter = unused.Clone();
            unusedAfter.Height = 1000;
            var xrefs = new List<(string, string, ICollection<string>)> { ("MB", "mb.dwg", new HashSet<string> { "t1", "t2" }) };

            int recorded = XrefDoorLinks.RecordTypeChanges(normalize, xrefs, new[] { same, unused }, new[] { same.Clone(), added, unusedAfter });

            Assert.Equal(0, recorded);
            Assert.Empty(normalize.Entries);
        }
    }
}
