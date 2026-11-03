using System.Linq;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Thẻ nguồn + vân tay + lớp vẽ của bộ triển khai (TK6, TK10).</summary>
    public class RoomDeployTagTests
    {
        [Fact]
        public void Tag_Round_Trips_And_Rejects_Bad_Values()
        {
            var tag = new DeployTag { DeployId = "d1", View = "A", Role = "Cut", SourceKind = "opening", SourceId = "o1", Key = "A/L/3", Fingerprint = "F" };

            DeployTag? back = DeployTag.FromValues(tag.ToValues());

            Assert.NotNull(back);
            Assert.Equal("opening", back!.SourceKind);
            Assert.Equal("A/L/3", back.Key);
            Assert.Equal("G", back.WithFingerprint("G").Fingerprint);
            Assert.Null(DeployTag.FromValues(new[] { "9", "d1", "", "", "", "", "", "" }));
            Assert.Null(DeployTag.FromValues(new[] { "1" }));
            Assert.Null(DeployTag.FromValues(null));
        }

        [Fact]
        public void Fingerprint_Changes_Only_With_Geometry_Or_Text()
        {
            string a = DeployFingerprint.Of("Line", "TPA_TK_CAT", new[] { 0.0, 0, 100, 0 });
            Assert.Equal(a, DeployFingerprint.Of("Line", "TPA_TK_CAT", new[] { 0.01, 0, 100, 0 }));
            Assert.NotEqual(a, DeployFingerprint.Of("Line", "TPA_TK_CAT", new[] { 0.0, 0, 120, 0 }));
            Assert.NotEqual(a, DeployFingerprint.Of("Line", "TPA_TK_MANH", new[] { 0.0, 0, 100, 0 }));
            Assert.NotEqual(DeployFingerprint.Of("Text", "L", new double[0], "A"), DeployFingerprint.Of("Text", "L", new double[0], "B"));
            Assert.Equal(16, a.Length);
        }

        [Fact]
        public void Layer_Styles_Grade_Line_Weights()
        {
            Assert.True(DeployLayers.For(DeployStroke.Cut).LineWeight > DeployLayers.For(DeployStroke.Visible).LineWeight);
            Assert.True(DeployLayers.For(DeployStroke.Visible).LineWeight > DeployLayers.For(DeployStroke.Thin).LineWeight);
            Assert.True(DeployLayers.For(DeployLayers.Hatch).LineWeight < DeployLayers.For(DeployStroke.Thin).LineWeight);
            Assert.Equal("CENTER", DeployLayers.For(DeployStroke.Axis).Linetype);
            Assert.Equal("TPA_TK_CHU", DeployLayers.For("không có").Name);
            Assert.Equal(DeployLayers.All.Count(), DeployLayers.All.Select(s => s.Name).Distinct().Count());
        }
    }
}
