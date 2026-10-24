using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    public class DoorTypeTests
    {
        [Fact]
        public void Defaults_Are_Valid_With_Fixed_Ids()
        {
            var first = DoorTypeRules.Defaults(new ProjectSettings());
            var second = DoorTypeRules.Defaults(new ProjectSettings());

            Assert.Empty(DoorTypeRules.Validate(first));
            Assert.Equal(first.Select(t => t.Id), second.Select(t => t.Id));
            Assert.Contains(first, t => t.Code == "S1" && t.SillHeight == 900 && t.Symbol == DoorSymbol.Window);
        }

        [Fact]
        public void NextCode_Keeps_Prefix()
        {
            var types = DoorTypeRules.Defaults(new ProjectSettings());

            Assert.Equal("D3", DoorTypeRules.NextCode(types, "D1"));
            Assert.Equal("S2", DoorTypeRules.NextCode(types, "S1"));
            Assert.Equal("DT1", DoorTypeRules.NextCode(types, "DT"));
        }

        [Fact]
        public void Validate_Reports_Duplicate_And_Size()
        {
            var types = DoorTypeRules.Defaults(new ProjectSettings());
            types[1].Code = "d1";
            types[2].Width = 0;

            var errors = DoorTypeRules.Validate(types);

            Assert.Contains(errors, e => e.Contains("trùng"));
            Assert.Contains(errors, e => e.Contains("bề rộng"));
        }

        [Fact]
        public void ApplyTo_Opening_Keeps_Hinge_And_Swing_And_Names_It()
        {
            DoorType type = DoorTypeRules.Defaults(new ProjectSettings())[1];
            var opening = new OpeningTemplate { Width = 900 }.CreateOpening(1500, OpeningHinge.End, OpeningSwing.Right);

            bool changed = DoorTypeRules.ApplyTo(type, opening, 1750);

            Assert.True(changed);
            Assert.Equal(type.Width, opening.Width, 9);
            Assert.Equal(1750, opening.Station, 9);
            Assert.Equal(OpeningHinge.End, opening.Hinge);
            Assert.Equal(OpeningSwing.Right, opening.Swing);
            Assert.Equal("D2", opening.Name);
            Assert.Equal(type.Id, opening.TypeId);
        }

        [Fact]
        public void TypeSet_And_Opening_TypeId_Roundtrip()
        {
            var set = new DoorTypeSet { Types = DoorTypeRules.Defaults(new ProjectSettings()) };
            DoorTypeSet back = DoorTypeStorage.Serializer.Unwrap(DoorTypeStorage.Serializer.Wrap(set));
            Assert.Equal(set.Types.Count, back.Types.Count);

            WallOpening opening = DoorTypeRules.ToTemplate(set.Types[0]).CreateOpening(0, OpeningHinge.Start, OpeningSwing.Left);
            WallOpening copy = JsonCodec.Deserialize<WallOpening>(JsonCodec.Serialize(opening));
            Assert.Equal(set.Types[0].Id, copy.TypeId);
        }
    }
}
