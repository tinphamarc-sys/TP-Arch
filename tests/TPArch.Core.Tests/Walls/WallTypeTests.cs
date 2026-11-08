using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallTypeTests
    {
        [Fact]
        public void Defaults_Have_Fixed_Ids_And_Unique_Codes()
        {
            var first = WallTypeRules.Defaults(NewSettings());
            var second = WallTypeRules.Defaults(NewSettings());

            Assert.Equal(first.Select(t => t.Id), second.Select(t => t.Id));
            Assert.Empty(WallTypeRules.Validate(first));
            // Quy chuẩn 07/11: không trát 100 / 200; có trát 110 = 15 + 80 + 15, 230 = 15 + 200 + 15. Mã = bề dày tổng.
            Assert.Equal(new[] { "T100", "T110", "T200", "T230" }, first.Select(t => t.Code));
            Assert.Equal(new[] { 100.0, 110, 200, 230 }, first.Select(WallTypeRules.TotalThickness));
            Assert.Contains(first, t => t.Code == "T110" && t.Thickness == 80 && t.Finishes.Left.Thickness == 15 && t.Finishes.Right.Type == FinishType.Inner);
            Assert.Contains(first, t => t.Code == "T230" && t.Thickness == 200 && t.Finishes.Right.Type == FinishType.Outer);
            Assert.All(first.Where(t => t.Code == "T100" || t.Code == "T200"), t => Assert.False(t.Finishes.Left.IsApplied || t.Finishes.Right.IsApplied));
        }

        [Fact]
        public void Duplicate_Code_Uses_Total_Thickness()
        {
            var types = WallTypeRules.Defaults(NewSettings());

            Assert.Equal("T110-2", WallTypeRules.Duplicate(types, types[1]).Code);
        }

        [Fact]
        public void NextCode_Skips_Used_Codes()
        {
            var types = WallTypeRules.Defaults(NewSettings());

            Assert.Equal("T110-2", WallTypeRules.NextCode(types, 110));
            Assert.Equal("T300", WallTypeRules.NextCode(types, 300));
        }

        [Fact]
        public void Validate_Reports_Duplicate_Code_And_Bad_Thickness()
        {
            var types = WallTypeRules.Defaults(NewSettings());
            types[1].Code = "t100";
            types[2].Thickness = 0;

            var errors = WallTypeRules.Validate(types);

            Assert.Contains(errors, e => e.Contains("trùng"));
            Assert.Contains(errors, e => e.Contains("bề dày"));
        }

        [Fact]
        public void ApplyTo_Wall_Changing_Thickness_Keeps_Center()
        {
            var types = WallTypeRules.Defaults(NewSettings());
            Wall wall = new WallTemplate { Thickness = 110, Justification = WallJustification.Left }
                .CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());
            double centerBefore = wall.CenterOffset;

            bool changed = WallTypeRules.ApplyTo(types.First(t => t.Code == "T230"), wall);

            Assert.True(changed);
            Assert.Equal(200, wall.Thickness, 9);
            Assert.Equal(centerBefore, wall.CenterOffset, 9);
            Assert.Equal(WallTypeRules.DefaultIdPrefix + "t230", wall.TypeId);
        }

        [Fact]
        public void ApplyTo_Template_Keeps_Placement()
        {
            var type = WallTypeRules.Defaults(NewSettings())[3];
            var template = new WallTemplate { Justification = WallJustification.Right, AxisOffset = 25, ManualHeight = true };

            WallTypeRules.ApplyTo(type, template);

            Assert.Equal(type.Id, template.TypeId);
            Assert.Equal(200, template.Thickness, 9);
            Assert.Equal(WallJustification.Right, template.Justification);
            Assert.Equal(25, template.AxisOffset, 9);
            Assert.True(template.ManualHeight);
        }

        [Fact]
        public void TypeSet_Roundtrips_Through_Envelope()
        {
            var set = new WallTypeSet { Types = WallTypeRules.Defaults(NewSettings()) };

            WallTypeSet back = WallTypeStorage.Serializer.Unwrap(WallTypeStorage.Serializer.Wrap(set));

            Assert.Equal(set.Types.Count, back.Types.Count);
            Assert.Equal(set.Types[2].Finishes.Right.Type, back.Types[2].Finishes.Right.Type);
        }

        [Fact]
        public void Wall_TypeId_Survives_Serialization_And_Template()
        {
            var template = new WallTemplate { TypeId = "abc" };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(3000, 0) }, false, NewSettings());

            Wall back = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));

            Assert.Equal("abc", back.TypeId);
            Assert.Equal("abc", WallTemplate.FromWall(back).TypeId);
        }
    }
}
