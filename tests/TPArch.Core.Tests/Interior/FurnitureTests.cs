using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    public class FurnitureTests
    {
        [Fact]
        public void Catalog_Has_Unique_Kinds_And_Shapes_Inside_Box()
        {
            Assert.Equal(FurnitureRules.Catalog.Count, FurnitureRules.Catalog.Select(c => c.Kind).Distinct().Count());
            foreach (FurnitureDefinition item in FurnitureRules.Catalog.Where(c => c.Kind != "dining6" && c.Kind != "desk"))
            {
                FurnitureShape shape = FurnitureRules.Shape(item.Kind, item.Width, item.Depth);
                Assert.True(shape.Lines.Count + shape.Circles.Count > 0, item.Kind);
                foreach (Segment2 line in shape.Lines)
                {
                    foreach (Vector2 p in new[] { line.Start, line.End })
                    {
                        Assert.InRange(p.X, -item.Width / 2 - 1e-6, item.Width / 2 + 1e-6);
                        Assert.InRange(p.Y, -1e-6, item.Depth + 1e-6);
                    }
                }
            }
        }

        [Fact]
        public void BlockName_Encodes_Kind_And_Size()
        {
            Assert.Equal("TPA_NT_BED2_1600x2000", FurnitureRules.BlockName("bed2", 1600, 2000));
            Assert.NotNull(FurnitureRules.Find("tub"));
            Assert.Null(FurnitureRules.Find("xyz"));
        }

        [Fact]
        public void Schedule_Groups_By_Name_Size_And_Lists_Rooms()
        {
            var bed = new Furniture { Name = "Giường đôi", Category = "Phòng ngủ", Width = 1600, Depth = 2000 };
            var bed2 = new Furniture { Name = "Giường đôi", Category = "Phòng ngủ", Width = 1600, Depth = 2000 };
            var wc = new Furniture { Name = "Bồn cầu", Category = "Vệ sinh", Width = 400, Depth = 700 };

            List<FurnitureScheduleRow> rows = FurnitureRules.Rows(new[] { (bed, "P1"), (bed2, "P2"), (wc, "P3") });

            Assert.Equal(2, rows.Count);
            FurnitureScheduleRow beds = rows.Single(r => r.Name == "Giường đôi");
            Assert.Equal(2, beds.Count);
            Assert.Equal(new[] { "P1", "P2" }, beds.Rooms);
            Assert.NotNull(FurnitureRules.Table(rows, new FurnitureSchedule()));
        }
    }
}
