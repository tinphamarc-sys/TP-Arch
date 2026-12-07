using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class PartnerBlocksTests
    {
        private static PartnerBlockInsert Plain() => new PartnerBlockInsert { InModel = true, Count = 10 };

        [Fact]
        public void Problem_Null_For_Plain_Insert()
        {
            Assert.Null(PartnerBlockRules.Problem(Plain()));
        }

        [Fact]
        public void Problem_Null_For_Full_Turn_Rotation()
        {
            PartnerBlockInsert insert = Plain();
            insert.Rotation = 2 * System.Math.PI;
            Assert.Null(PartnerBlockRules.Problem(insert));
        }

        [Theory]
        [InlineData(0.5, 1, 1, 1, true)]
        [InlineData(0, 2, 2, 2, true)]
        [InlineData(0, -1, 1, 1, true)]
        [InlineData(0, 1, 1, 1, false)]
        public void Problem_When_Rotated_Scaled_Or_Mirrored(double rotation, double sx, double sy, double sz, bool flat)
        {
            PartnerBlockInsert insert = Plain();
            insert.Rotation = rotation;
            insert.ScaleX = sx;
            insert.ScaleY = sy;
            insert.ScaleZ = sz;
            insert.Flat = flat;
            Assert.Contains("xoay", PartnerBlockRules.Problem(insert));
        }

        [Fact]
        public void Problem_When_Nested_Dynamic_Attributes_Or_Empty()
        {
            PartnerBlockInsert nested = Plain();
            nested.InModel = false;
            Assert.Contains("block khác", PartnerBlockRules.Problem(nested));

            PartnerBlockInsert dynamic = Plain();
            dynamic.Dynamic = true;
            Assert.Contains("block động", PartnerBlockRules.Problem(dynamic));

            PartnerBlockInsert attributes = Plain();
            attributes.HasAttributes = true;
            Assert.Contains("thuộc tính", PartnerBlockRules.Problem(attributes));

            PartnerBlockInsert empty = Plain();
            empty.Count = 0;
            Assert.Equal("block trống", PartnerBlockRules.Problem(empty));
        }

        [Fact]
        public void Problem_When_Tool_Object_Or_Level_Or_Section_Block()
        {
            PartnerBlockInsert tool = Plain();
            tool.ToolObject = true;
            Assert.Contains("TP-Arch", PartnerBlockRules.Problem(tool));

            PartnerBlockInsert level = Plain();
            level.Group = new GroupBlockData { Group = GroupBlockGroups.Walls, LevelId = "L1" };
            Assert.Contains("block tầng", PartnerBlockRules.Problem(level));

            PartnerBlockInsert section = Plain();
            section.Group = new GroupBlockData { ViewKind = SectionBlockRules.Kind };
            Assert.Contains("mặt cắt", PartnerBlockRules.Problem(section));
        }

        [Fact]
        public void Problem_When_Already_Open()
        {
            PartnerBlockInsert insert = Plain();
            insert.Group = new GroupBlockData { Group = GroupBlockGroups.Partner, Editing = true };
            Assert.Contains("đang mở", PartnerBlockRules.Problem(insert));
        }

        [Fact]
        public void Reopen_Allowed_At_Same_Place_And_For_Moved_Block_Without_Tool_Objects()
        {
            PartnerBlockInsert same = Plain();
            same.Group = new GroupBlockData { Group = GroupBlockGroups.Partner };
            same.HasToolObjects = true;
            Assert.Null(PartnerBlockRules.Problem(same));

            PartnerBlockInsert movedPlain = Plain();
            movedPlain.Shift = 5000;
            Assert.Null(PartnerBlockRules.Problem(movedPlain));
        }

        [Fact]
        public void Problem_When_Moved_Block_Holds_Tool_Objects()
        {
            PartnerBlockInsert insert = Plain();
            insert.Group = new GroupBlockData { Group = GroupBlockGroups.Partner };
            insert.HasToolObjects = true;
            insert.Shift = 5000;
            Assert.Contains("chỗ lúc chuẩn hóa", PartnerBlockRules.Problem(insert));
        }

        [Fact]
        public void IsPartner_Only_For_Partner_Group()
        {
            Assert.True(PartnerBlockRules.IsPartner(new GroupBlockData { Group = GroupBlockGroups.Partner }));
            Assert.False(PartnerBlockRules.IsPartner(new GroupBlockData { Group = GroupBlockGroups.Walls }));
            Assert.False(PartnerBlockRules.IsPartner(new GroupBlockData { Group = GroupBlockGroups.Partner, ViewKind = SectionBlockRules.Kind }));
            Assert.False(PartnerBlockRules.IsPartner(null));
            Assert.DoesNotContain(GroupBlockGroups.Partner, GroupBlockGroups.All);
        }

        [Fact]
        public void Session_Inflates_Box_By_Margin()
        {
            PartnerBlockEdit edit = PartnerBlockRules.Session(100, new Vector2(5000, 4000), new Vector2(0, 0));
            Assert.Equal(100, edit.Seed);
            Assert.Equal(-PartnerBlockRules.Margin, edit.MinX, 6);
            Assert.Equal(-PartnerBlockRules.Margin, edit.MinY, 6);
            Assert.Equal(5000 + PartnerBlockRules.Margin, edit.MaxX, 6);
            Assert.Equal(4000 + PartnerBlockRules.Margin, edit.MaxY, 6);
        }

        [Theory]
        [InlineData(null, false, true)] // nét CAD thường vẽ thêm
        [InlineData(BimKinds.Wall, false, true)]
        [InlineData(BimKinds.Door, false, true)]
        [InlineData(BimKinds.Column, false, true)]
        [InlineData(BimKinds.Furniture, false, true)]
        [InlineData(BimKinds.SeenLine, false, true)]
        [InlineData(BimKinds.Tag, true, true)] // hatch / vùng tường mang thẻ vùng
        [InlineData(BimKinds.Tag, false, false)]
        [InlineData(BimKinds.Room, false, false)]
        [InlineData(BimKinds.Grid, false, false)]
        [InlineData(BimKinds.GridAxis, false, false)]
        [InlineData(BimKinds.Schedule, false, false)]
        public void Joins_By_Kind(string? kind, bool region, bool expected)
        {
            PartnerBlockEdit edit = PartnerBlockRules.Session(100, new Vector2(0, 0), new Vector2(5000, 4000));
            Assert.Equal(expected, PartnerBlockRules.Joins(edit, 150, new Vector2(2000, 2000), kind, region, false));
        }

        [Fact]
        public void Joins_Needs_Session_Handle_Center_In_Box_And_Not_Deploy()
        {
            PartnerBlockEdit edit = PartnerBlockRules.Session(100, new Vector2(0, 0), new Vector2(5000, 4000));
            var inside = new Vector2(2000, 2000);
            Assert.True(PartnerBlockRules.Joins(edit, 100, inside, BimKinds.Wall, false, false));
            Assert.False(PartnerBlockRules.Joins(edit, 99, inside, BimKinds.Wall, false, false)); // có trước lúc mở
            Assert.False(PartnerBlockRules.Joins(edit, 150, new Vector2(9000, 2000), BimKinds.Wall, false, false)); // ngoài vùng block
            Assert.True(PartnerBlockRules.Joins(edit, 150, new Vector2(5500, 2000), BimKinds.Wall, false, false)); // trong phần nới
            Assert.False(PartnerBlockRules.Joins(edit, 150, null, BimKinds.Wall, false, false)); // không đo được khung bao
            Assert.False(PartnerBlockRules.Joins(edit, 150, inside, null, false, true)); // hình triển khai
            Assert.False(PartnerBlockRules.Joins(null, 150, inside, BimKinds.Wall, false, false));
        }

        [Fact]
        public void Describe_Shows_First_Name_And_Rest_Count()
        {
            Assert.Equal(string.Empty, PartnerBlockRules.Describe(new List<string>()));
            Assert.Equal("MB-T1", PartnerBlockRules.Describe(new List<string> { "MB-T1" }));
            Assert.Equal("MB-T1 +2", PartnerBlockRules.Describe(new List<string> { "MB-T1", "MB-T2", "MB-T3" }));
        }

        [Fact]
        public void GroupBlockData_Keeps_PartnerEdit_And_Reads_Old_Data_Without_It()
        {
            var data = new GroupBlockData { Group = GroupBlockGroups.Partner, Location = "MB T1", Editing = true };
            data.PartnerEdit = PartnerBlockRules.Session(4096, new Vector2(0, 0), new Vector2(100, 200));
            GroupBlockData back = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(data));
            Assert.True(PartnerBlockRules.IsPartner(back));
            Assert.NotNull(back.PartnerEdit);
            Assert.Equal(4096, back.PartnerEdit!.Seed);
            Assert.Equal(200 + PartnerBlockRules.Margin, back.PartnerEdit.MaxY, 6);

            GroupBlockData old = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(new GroupBlockData { Group = GroupBlockGroups.Walls, LevelId = "L1" }));
            Assert.Null(old.PartnerEdit);
            Assert.DoesNotContain("partnerEdit", GroupBlockStorage.Serializer.Wrap(new GroupBlockData { Group = GroupBlockGroups.Walls }).Payload);
        }
    }
}
