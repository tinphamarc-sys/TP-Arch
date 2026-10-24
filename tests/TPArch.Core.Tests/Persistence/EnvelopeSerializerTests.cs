using System.IO;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    public class EnvelopeSerializerTests
    {
        [DataContract]
        public sealed class SampleWall
        {
            [DataMember(Name = "name")]
            public string Name { get; set; } = string.Empty;

            [DataMember(Name = "thickness")]
            public double Thickness { get; set; }

            [DataMember(Name = "height", EmitDefaultValue = false)]
            public double Height { get; set; }
        }

        [Fact]
        public void Wrap_Then_Unwrap_Roundtrips_Including_Vietnamese_Text()
        {
            var serializer = new EnvelopeSerializer<SampleWall>("tpa.sample", 1);
            var wall = new SampleWall { Name = "Tường gạch đất sét nung", Thickness = 110, Height = 3200 };

            DataEnvelope envelope = serializer.Wrap(wall);
            SampleWall back = serializer.Unwrap(envelope);

            Assert.Equal("tpa.sample", envelope.Type);
            Assert.Equal(1, envelope.SchemaVersion);
            Assert.Equal(wall.Name, back.Name);
            Assert.Equal(110, back.Thickness);
            Assert.Equal(3200, back.Height);
        }

        [Fact]
        public void Unwrap_Runs_Migrations_In_Order()
        {
            // v1 lưu "thick", v2 đổi tên thành "thickness" và thêm "height" mặc định 3000.
            var serializer = new EnvelopeSerializer<SampleWall>("tpa.sample", 2)
                .AddMigration(1, json => json.Replace("\"thick\":", "\"thickness\":").TrimEnd('}') + ",\"height\":3000}");

            var oldEnvelope = new DataEnvelope("tpa.sample", 1, "{\"name\":\"T\",\"thick\":220}");
            SampleWall wall = serializer.Unwrap(oldEnvelope);

            Assert.Equal(220, wall.Thickness);
            Assert.Equal(3000, wall.Height);
        }

        [Fact]
        public void Unwrap_Newer_Schema_Than_Supported_Throws()
        {
            var serializer = new EnvelopeSerializer<SampleWall>("tpa.sample", 1);
            var future = new DataEnvelope("tpa.sample", 5, "{}");

            Assert.Throws<InvalidDataException>(() => serializer.Unwrap(future));
        }

        [Fact]
        public void Unwrap_Wrong_Type_Throws()
        {
            var serializer = new EnvelopeSerializer<SampleWall>("tpa.sample", 1);
            Assert.Throws<InvalidDataException>(() => serializer.Unwrap(new DataEnvelope("tpa.other", 1, "{}")));
        }

        [Fact]
        public void Unwrap_Missing_Migration_Throws()
        {
            var serializer = new EnvelopeSerializer<SampleWall>("tpa.sample", 3).AddMigration(2, json => json);
            Assert.Throws<InvalidDataException>(() => serializer.Unwrap(new DataEnvelope("tpa.sample", 1, "{}")));
        }
    }
}
