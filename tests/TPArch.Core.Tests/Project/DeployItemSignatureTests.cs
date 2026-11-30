using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class DeployItemSignatureTests
    {
        private static DeployLine Line(double x) => new DeployLine(new Segment2(new Vector2(0, 0), new Vector2(x, 0)), DeployStroke.Cut, new DeploySource("wall", "w1"));

        [Fact]
        public void Same_Input_Gives_Same_Signature()
        {
            Assert.Equal(DeployItemSignature.Of("v", Line(100)), DeployItemSignature.Of("v", Line(100)));
        }

        [Fact]
        public void Changed_Geometry_Context_Or_Property_Changes_Signature()
        {
            string basic = DeployItemSignature.Of("v", Line(100));
            var other = new DeployLine(Line(100).Line, DeployStroke.Thin, new DeploySource("wall", "w1")); // khác kiểu nét

            Assert.NotEqual(basic, DeployItemSignature.Of("v", Line(101)));
            Assert.NotEqual(basic, DeployItemSignature.Of("w", Line(100)));
            Assert.NotEqual(basic, DeployItemSignature.Of("v", other));
        }

        [Fact]
        public void Zero_Length_Segment_Does_Not_Throw()
        {
            Assert.NotEmpty(DeployItemSignature.Of(Line(0)));
        }

        [Fact]
        public void Nested_Lists_Are_Compared_By_Content()
        {
            var a = new List<List<Vector2>> { new List<Vector2> { new Vector2(0, 0), new Vector2(1, 1) } };
            var b = new List<List<Vector2>> { new List<Vector2> { new Vector2(0, 0), new Vector2(1, 2) } };

            Assert.NotEqual(DeployItemSignature.Of(a), DeployItemSignature.Of(b));
        }

        [Fact]
        public void Tag_Signature_Round_Trips_Without_Ref_Or_Note()
        {
            var tag = new DeployTag { DeployId = "d", View = "plan", Key = "plan/L/0", Fingerprint = "f" };

            DeployTag? read = DeployTag.FromValues(tag.WithSig("abc/0/1").ToValues());

            Assert.Equal("abc/0/1", read!.Sig);
            Assert.Null(read.Ref);
            Assert.Equal(string.Empty, read.Note);
        }
    }
}
