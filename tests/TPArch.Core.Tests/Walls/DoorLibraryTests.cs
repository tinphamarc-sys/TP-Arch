using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Model cửa + chi tiết vẽ (spec door-library.md). Tường thẳng 4500 dày 200 tim giữa → mặt trái +100, phải −100.</summary>
    public class DoorLibraryTests
    {
        private static OpeningSymbol Draw(OpeningStyle style, string symbol = DoorSymbol.Door1, double width = 900,
            string hinge = OpeningHinge.Start, string swing = OpeningSwing.Left)
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            WallOpening opening = new OpeningTemplate { Width = width, Style = style }.CreateOpening(2250, hinge, swing);
            wall.Openings.Add(opening);
            return WallGeometry.Compute(wall, _ => symbol).Symbols.Single();
        }

        private static bool HasPoint(OpeningSymbol symbol, double x, double y) =>
            symbol.Lines.Any(l => l.Start.DistanceTo(new Vector2(x, y)) < 1e-6 || l.End.DistanceTo(new Vector2(x, y)) < 1e-6);

        [Fact]
        public void Frame_Draws_Two_Jambs_And_Shrinks_Leaf()
        {
            OpeningSymbol symbol = Draw(new OpeningStyle { FrameWidth = 50 });

            Assert.Equal(7, symbol.Lines.Count);          // 2 × 3 nét khuôn + 1 nét cánh
            ArcData arc = symbol.Arcs.Single();
            Assert.Equal(800, arc.Radius, 6);             // 900 − 2 × 50
            Assert.Equal(1850, arc.Center.X, 6);          // bản lề lùi vào sau khuôn
        }

        [Fact]
        public void Leaf_Thickness_Draws_Rectangle_Inside_Swing()
        {
            OpeningSymbol symbol = Draw(new OpeningStyle { LeafThickness = 40 });

            Assert.Equal(4, symbol.Lines.Count);
            Assert.True(HasPoint(symbol, 1800, 1000));    // đầu cánh (mở 90° lên phía trái tường)
            Assert.True(HasPoint(symbol, 1840, 1000));    // bề dày nằm về phía vị trí đóng
        }

        [Fact]
        public void Swing_Angle_Sets_Leaf_And_Arc()
        {
            OpeningSymbol symbol = Draw(new OpeningStyle { SwingAngle = 45 });

            ArcData arc = symbol.Arcs.Single();
            Assert.Equal(Math.PI / 4, arc.EndAngle - arc.StartAngle, 6);
            double d = 900 * Math.Sqrt(0.5);
            Assert.True(HasPoint(symbol, 1800 + d, 100 + d));
        }

        [Fact]
        public void Door2_Leaf_Ratio_Splits_Unequal_Leaves()
        {
            OpeningSymbol symbol = Draw(new OpeningStyle { LeafRatio = 0.7 }, DoorSymbol.Door2, 1000);

            Assert.Equal(new[] { 300.0, 700.0 }, symbol.Arcs.Select(a => Math.Round(a.Radius, 6)).OrderBy(r => r));
            Assert.Equal(700, symbol.Arcs.Single(a => Math.Abs(a.Center.X - 1750) < 1e-6).Radius, 6); // cánh phía bản lề
        }

        [Theory]
        [InlineData(OpeningHinge.Start, OpeningSwing.Left, 1350, 100, 0, false)]
        [InlineData(OpeningHinge.Start, OpeningSwing.Right, 1350, -100, 0, true)]
        [InlineData(OpeningHinge.End, OpeningSwing.Left, 3150, 100, Math.PI, true)]
        public void Block_Placement_Follows_Hinge_And_Swing(string hinge, string swing, double x, double y, double rotation, bool mirror)
        {
            var style = new OpeningStyle { BlockName = "TPA_DOOR_TEST", BlockBaseWidth = 900 };

            BlockPlacement? block = Draw(style, DoorSymbol.Door1, 1800, hinge, swing).Block;

            Assert.NotNull(block);
            Assert.Equal(x, block!.Origin.X, 6);
            Assert.Equal(y, block.Origin.Y, 6);
            Assert.Equal(rotation, Math.Abs(block.Rotation), 6);
            Assert.Equal(2, block.Scale, 6);              // 1800 / 900
            Assert.Equal(mirror, block.Mirror);
        }

        [Fact]
        public void Default_Style_Has_No_Block()
        {
            Assert.Null(Draw(new OpeningStyle()).Block);
        }

        [Fact]
        public void Import_Renames_New_And_Replaces_Same_Id()
        {
            var library = new DoorLibrary();
            DoorModel a = DoorModel.CreateNew("Cửa gỗ");
            library.Models.Add(a);

            var other = new DoorLibrary();
            DoorModel updated = a.Clone();
            updated.Width = 1000;
            other.Models.Add(updated);
            other.Models.Add(DoorModel.CreateNew("Cửa gỗ"));

            Assert.Equal(2, library.Import(other));
            Assert.Equal(2, library.Models.Count);
            Assert.Equal(1000, library.Find(a.Id)!.Width, 6);
            Assert.Contains(library.Models, m => m.Name == "Cửa gỗ (2)");
        }

        [Fact]
        public void Library_Roundtrips_Json_With_Style()
        {
            var library = new DoorLibrary();
            DoorModel model = DoorModel.CreateNew("Cửa nhôm");
            model.Style.FrameWidth = 60;
            model.Style.SwingAngle = 120;
            library.Models.Add(model);

            DoorLibrary back = JsonCodec.Deserialize<DoorLibrary>(JsonCodec.Serialize(library));

            DoorModel read = back.Models.Single();
            Assert.Equal("Cửa nhôm", read.Name);
            Assert.Equal(60, read.Style.FrameWidth, 6);
            Assert.Equal(120, read.Style.SwingAngle, 6);
        }

        [Fact]
        public void Legacy_Opening_Json_Gets_Default_Style()
        {
            WallOpening opening = JsonCodec.Deserialize<WallOpening>("{\"id\":\"x\",\"station\":1000,\"width\":900}");

            Assert.NotNull(opening.Style);
            Assert.Equal(90, opening.Style.SwingAngle, 6);
            Assert.False(opening.Style.HasBlock);
        }

        [Fact]
        public void Apply_Model_Keeps_Size_And_Name_When_Asked()
        {
            WallOpening opening = new OpeningTemplate { Width = 800, Height = 2100, Name = "D3" }
                .CreateOpening(1000, OpeningHinge.Start, OpeningSwing.Left);
            DoorModel model = DoorModel.CreateNew("Cửa gỗ");
            model.Width = 900;
            model.Style.FrameWidth = 50;
            model.OpeningName = "D";

            DoorModelApplier.Apply(opening, model, keepSize: true);

            Assert.Equal(800, opening.Width, 6);
            Assert.Equal("D3", opening.Name);
            Assert.Equal(50, opening.Style.FrameWidth, 6);
            Assert.True(DoorModelApplier.Uses(opening, model.Id));

            DoorModelApplier.Apply(opening, model, keepSize: false);
            Assert.Equal(900, opening.Width, 6);
        }

        [Fact]
        public void Style_Normalize_Clamps_Values()
        {
            OpeningStyle style = new OpeningStyle { SwingAngle = 500, LeafRatio = 0, FrameWidth = -5, BlockName = "X" }.Normalize();

            Assert.Equal(OpeningStyle.MaxSwingAngle, style.SwingAngle, 6);
            Assert.Equal(0.1, style.LeafRatio, 6);
            Assert.Equal(0, style.FrameWidth, 6);
            Assert.Equal(string.Empty, style.BlockName); // block không có bề rộng gốc → bỏ
        }
    }
}
