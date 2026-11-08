using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    /// <summary>Cột / dầm / sàn thành block có tên + thuộc tính, áp sửa trên block (ADR-0011, spec interop I5).</summary>
    public class ComponentObjectsTests
    {
        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static BimFingerprint Pose(double x, double y, double rotation = 0, double sx = 1, double sy = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = sx, ScaleY = sy };

        private static Column MakeColumn(ColumnType type) => ColumnRules.Create(type, new Vector2(1000, 2000), 0, "C1");

        private static Beam MakeBeam() => BeamRules.Create(ComponentFixtures.Beams()[1], new Vector2(0, 0), new Vector2(6000, 0), 50, "B/1-2");

        private static Slab MakeSlab() => SlabRules.Create(SlabRules.Defaults()[1],
            new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) }, new Vector2(2000, 1500), "S1");

        [Fact]
        public void Column_Block_Is_Shared_By_Same_Section_And_Differs_By_Size()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column a = MakeColumn(types[0]);
            Column b = MakeColumn(types[0]);
            b.Center = new Vector2(9000, 9000);
            Column c = MakeColumn(types[2]);

            string name = ComponentObjects.ColumnBlockName(a, "C-220", "COLUMN");
            Assert.StartsWith("TPA_COT_C220_", name);
            Assert.Equal(name, ComponentObjects.ColumnBlockName(b, "C-220", "COLUMN"));
            Assert.NotEqual(name, ComponentObjects.ColumnBlockName(c, "C-220", "COLUMN"));
        }

        [Fact]
        public void Beam_And_Slab_Blocks_Are_Per_Object()
        {
            Assert.StartsWith("TPA_DAM_DM220_", ComponentObjects.BlockName(ComponentObjects.BeamPrefix, "DM220", "a"));
            Assert.StartsWith("TPA_SAN_SAN_", ComponentObjects.BlockName(ComponentObjects.SlabPrefix, null, "a"));
            Assert.NotEqual(ComponentObjects.BlockName(ComponentObjects.BeamPrefix, "X", "a"), ComponentObjects.BlockName(ComponentObjects.BeamPrefix, "X", "b"));
        }

        [Fact]
        public void Attribute_Values_Follow_Data()
        {
            Column column = MakeColumn(ComponentFixtures.Columns()[1]);
            column.Height = 3300;
            Dictionary<string, string> values = ComponentObjects.ColumnValues(column, "C1");

            Assert.Equal("C1", values[ComponentAttributeTags.Mark]);
            Assert.Equal("220", values[ComponentAttributeTags.Width]);
            Assert.Equal("300", values[ComponentAttributeTags.Depth]);
            Assert.Equal("3300", values[ComponentAttributeTags.Height]);
            Assert.Equal("400", ComponentObjects.BeamValues(MakeBeam(), "D")[ComponentAttributeTags.Height]);
            Assert.Equal("120", ComponentObjects.SlabValues(MakeSlab(), "S")[ComponentAttributeTags.Thickness]);
        }

        [Fact]
        public void Column_Size_Edit_Matches_Type_Or_Becomes_Custom()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column column = MakeColumn(types[0]);

            ComponentSyncResult result = ComponentSync.ApplyColumn(column, new[] { Attr(ComponentAttributeTags.Depth, "300") }, types);
            Assert.True(result.Changed);
            Assert.Equal(types[1].Id, column.TypeId);

            ComponentSync.ApplyColumn(column, new[] { Attr(ComponentAttributeTags.Width, "450") }, types);
            Assert.Equal(450, column.Width, 6);
            Assert.Equal(string.Empty, column.TypeId);
        }

        [Fact]
        public void Round_Column_Depth_Follows_Diameter()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column column = MakeColumn(types[3]);

            ComponentSync.ApplyColumn(column, new[] { Attr(ComponentAttributeTags.Width, "400") }, types);

            Assert.Equal(400, column.Depth, 6);
        }

        [Fact]
        public void Column_Type_Mark_Height_Base()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column column = MakeColumn(types[0]);
            column.HeightByLevel = true;

            ComponentSyncResult result = ComponentSync.ApplyColumn(column, new[]
            {
                Attr(ComponentAttributeTags.TypeCode, types[2].Code.ToLowerInvariant()),
                Attr(ComponentAttributeTags.Mark, "C9"),
                Attr(ComponentAttributeTags.Height, "3600"),
                Attr(ComponentAttributeTags.BaseElevation, "-500"),
            }, types);

            Assert.True(result.Ok);
            Assert.Equal(types[2].Id, column.TypeId);
            Assert.Equal("C9", column.Mark);
            Assert.False(column.HeightByLevel);
            Assert.Equal(3600, column.Height, 6);
            Assert.Equal(-500, column.BaseElevation, 6);
        }

        [Fact]
        public void Bad_Values_Change_Nothing()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column column = MakeColumn(types[0]);
            string before = TPArch.Core.Persistence.JsonCodec.Serialize(column);

            ComponentSyncResult result = ComponentSync.ApplyColumn(column,
                new[] { Attr(ComponentAttributeTags.Mark, "C9"), Attr(ComponentAttributeTags.Width, "-1"), Attr(ComponentAttributeTags.TypeCode, "XX") }, types);

            Assert.Equal(2, result.Errors.Count);
            Assert.Equal(before, TPArch.Core.Persistence.JsonCodec.Serialize(column));
        }

        [Fact]
        public void Beam_Height_And_Top_Edit()
        {
            Beam beam = MakeBeam();
            beam.TopByLevel = true;

            ComponentSyncResult result = ComponentSync.ApplyBeam(beam,
                new[] { Attr(ComponentAttributeTags.Height, "600"), Attr(ComponentAttributeTags.Width, "300"), Attr(ComponentAttributeTags.TopElevation, "3550") },
                ComponentFixtures.Beams());

            Assert.True(result.Ok);
            Assert.Equal(600, beam.Depth, 6);
            Assert.Equal(ComponentFixtures.Beams()[3].Id, beam.TypeId);
            Assert.False(beam.TopByLevel);
            Assert.Equal(3550, beam.TopElevation, 6);
        }

        [Fact]
        public void Slab_Thickness_Edit()
        {
            Slab slab = MakeSlab();

            ComponentSync.ApplySlab(slab, new[] { Attr(ComponentAttributeTags.Thickness, "150") }, SlabRules.Defaults());

            Assert.Equal(150, slab.Thickness, 6);
            Assert.Equal(SlabRules.Defaults()[2].Id, slab.TypeId);
        }

        [Fact]
        public void Move_Column_With_Block_Pose()
        {
            Column column = MakeColumn(ComponentFixtures.Columns()[0]);

            ComponentSyncResult result = ComponentSync.MoveColumn(column, Pose(1000, 2000), Pose(1500, 2000, Math.PI / 2));

            Assert.True(result.Changed);
            Assert.Equal(1500, column.X, 6);
            Assert.Equal(2000, column.Y, 6);
            Assert.Equal(Math.PI / 2, column.Rotation, 6);
        }

        [Fact]
        public void Mirror_Beam_Flips_Offset_Side()
        {
            Beam beam = MakeBeam();

            ComponentSyncResult result = ComponentSync.MoveBeam(beam, Pose(0, 0), Pose(0, 0, 0, sx: -1));

            Assert.True(result.Changed);
            Assert.Equal(-50, beam.Offset, 6);
            Assert.Equal(0, beam.X, 6);
            Assert.Equal(Math.PI, beam.Angle, 6);
            Assert.Equal(6000, beam.Length, 6);
        }

        [Fact]
        public void Mirror_Slab_Keeps_Counter_Clockwise_Boundary()
        {
            Slab slab = MakeSlab();

            ComponentSync.MoveSlab(slab, Pose(0, 0), Pose(10000, 0, 0, sx: -1));

            Assert.True(Polyline2.SignedArea(slab.Points) > 0);
            Assert.Equal(8000, slab.LabelX, 6);
            Assert.True(slab.Points.All(p => p.X >= 6000 - 1e-6 && p.X <= 10000 + 1e-6));
        }

        [Fact]
        public void Scale_Is_Error()
        {
            Assert.False(ComponentSync.MoveSlab(MakeSlab(), Pose(0, 0), Pose(0, 0, 0, 2, 2)).Ok);
        }
    }
}
