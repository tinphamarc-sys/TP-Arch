using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallStorageTests
    {
        [Fact]
        public void Wrap_Unwrap_Round_Trip()
        {
            Wall wall = new WallTemplate { Name = "T4" }.CreateWall(new[] { P(0, 0), P(4500, 0), P(4500, 3000) }, false, NewSettings());

            DataEnvelope envelope = WallStorage.Serializer.Wrap(wall);
            Wall copy = WallStorage.Serializer.Unwrap(envelope);

            Assert.True(WallStorage.IsWall(envelope));
            Assert.Equal(JsonCodec.Serialize(wall), JsonCodec.Serialize(copy));
        }

        [Fact]
        public void Unwrap_Minimal_Json_Gets_Defaults()
        {
            var envelope = new DataEnvelope(WallStorage.DataType, 1, "{\"id\":\"a\",\"path\":[{\"x\":0,\"y\":0},{\"x\":100,\"y\":0}]}");
            Wall wall = WallStorage.Serializer.Unwrap(envelope);

            Assert.Equal(WallJustification.Left, wall.Justification);
            Assert.NotNull(wall.Finishes.Top);
            Assert.Empty(wall.Openings);
            Assert.Equal(2, wall.Path.Count);
        }

        [Fact]
        public void End_Coat_Flags_Round_Trip_And_Are_Omitted_When_Default()
        {
            Wall wall = Straight(1000, 110, WallJustification.Left);
            Assert.DoesNotContain("noStartCoat", JsonCodec.Serialize(wall));   // bản vẽ cũ / mặc định: không ghi thêm trường

            wall.NoEndCoat = true;
            Wall copy = WallStorage.Serializer.Unwrap(WallStorage.Serializer.Wrap(wall));
            Assert.False(copy.NoStartCoat);
            Assert.True(copy.NoEndCoat);
        }

        [Fact]
        public void Json_Uses_Stable_Field_Names()
        {
            string json = JsonCodec.Serialize(Straight(1000, 110, WallJustification.Left));
            Assert.Contains("\"thickness\":110", json);
            Assert.Contains("\"justification\":\"left\"", json);
            Assert.Contains("\"finishes\":{", json);
        }
    }
}
