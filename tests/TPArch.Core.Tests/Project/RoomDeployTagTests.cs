using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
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

        [Fact]
        public void Tag_Round_Trips_Note_Memory_After_Ref()
        {
            var tag = new DeployTag { DeployId = "d1", View = "A", Role = "Text", Key = "A/N/ceiling", Fingerprint = "F" }.WithNote(DeployNoteRules.Memory(new Vector2(10, 20), "Sơn"));
            IReadOnlyList<string> values = tag.ToValues();
            Assert.Equal(10, values.Count);
            Assert.Equal(string.Empty, values[8]); // chưa có điểm mốc → ô 9 rỗng
            DeployTag back = DeployTag.FromValues(values)!;
            Assert.Null(back.Ref);
            Assert.True(DeployNoteRules.TryRead(back.Note, out Vector2 anchor, out string text));
            Assert.Equal(new Vector2(10, 20), anchor);
            Assert.Equal("Sơn", text);
            Assert.Equal(8, new DeployTag { DeployId = "d1" }.ToValues().Count); // thẻ thường không đổi
        }

        [Fact]
        public void Note_Follow_Moves_Arrow_And_Text_Unless_User_Changed_Them()
        {
            string memory = DeployNoteRules.Memory(new Vector2(100, 100), "Sơn nước");
            // Người dùng chỉ dời chữ: chấm vẫn ở chỗ tool đặt → đi theo cấu kiện; chữ chưa sửa → theo dữ liệu mới.
            (Vector2 arrow, string text) = DeployNoteRules.Follow(new Vector2(100, 100.5), "Sơn nước", memory, new Vector2(150, 90), "Sơn bả", 1);
            Assert.Equal(new Vector2(150, 90), arrow);
            Assert.Equal("Sơn bả", text);
            // Người dùng đã dời chấm + sửa chữ → giữ cả hai.
            (arrow, text) = DeployNoteRules.Follow(new Vector2(300, 40), "Sơn epoxy", memory, new Vector2(150, 90), "Sơn bả", 1);
            Assert.Equal(new Vector2(300, 40), arrow);
            Assert.Equal("Sơn epoxy", text);
            // Không đọc được chỗ nhớ → giữ nguyên.
            (arrow, text) = DeployNoteRules.Follow(new Vector2(1, 2), "A", string.Empty, new Vector2(5, 5), "B", 1);
            Assert.Equal(new Vector2(1, 2), arrow);
            Assert.Equal("A", text);
        }
    }
}
