using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Ký hiệu cửa quét chọn (V8b, người dùng chốt 09/12 — spec annotate-free mục 2b).</summary>
    public class DoorTagsTests
    {
        [Theory]
        [InlineData(0, "±0.000")]
        [InlineData(900, "+0.900")]
        [InlineData(1200.4, "+1.200")]
        [InlineData(-450, "-0.450")]
        public void Level_Text_Is_Sill_In_Metres_Like_A_Level_Mark(double sill, string expected) =>
            Assert.Equal(expected, DoorTagRules.LevelText(sill));

        [Fact]
        public void Standard_Shape_Matches_The_Company_Block()
        {
            DoorTagShape shape = DoorTagRules.Standard(true, true);

            Assert.Equal(4.8, shape.CircleRadius, 6); // block mẫu Ø12 thu đều × 0,8 (người dùng 09/12: mã 200, dòng dưới 150 ở 1/100)
            Assert.True(shape.Wipeout);
            Assert.Equal(1.2, shape.Dividers[0].Start.Y, 6);
            Assert.Equal(-1.2, shape.Dividers[1].Start.Y, 6);
            Assert.Equal(5.80948 * 0.8, shape.Dividers[0].End.X, 4);
            Assert.Equal(new[] { "MA", "KICHTHUOC", "CAODO" }, shape.Rows.Select(r => r.Tag).ToArray());
            Assert.Equal(new[] { 2.0, 1.5, 1.5 }, shape.Rows.Select(r => r.Height).ToArray());
            Assert.Equal(1.2 + (0.54069 * 0.8), shape.Rows[0].Anchor.Y, 4);
            Assert.Equal(1.2 - (0.66 * 0.8) - 1.5, shape.Rows[1].Anchor.Y, 4);
            Assert.Equal(-1.2 - (0.66 * 0.8) - 1.5, shape.Rows[2].Anchor.Y, 4);
            Assert.All(shape.Rows, r => Assert.Equal(0.8, r.WidthFactor));
            Assert.All(shape.Rows, r => Assert.InRange(r.MaxWidth, 1, 9.6)); // chữ dài co lại cho vừa vòng
            Assert.True(shape.Rows[1].MaxWidth > shape.Rows[2].MaxWidth); // dòng giữa rộng hơn dòng dưới cùng
            Assert.StartsWith(DoorTagRules.BlockPrefix + DoorTagRules.StandardKey, DoorTagRules.BlockName(shape));
        }

        [Fact]
        public void Hiding_Rows_Gives_Another_Block_And_Keeps_The_Code()
        {
            DoorTagShape full = DoorTagRules.Standard(true, true);
            DoorTagShape codeOnly = DoorTagRules.Standard(false, false);
            DoorTagShape noLevel = DoorTagRules.Standard(true, false);

            Assert.Single(codeOnly.Rows);
            Assert.Empty(codeOnly.Dividers);
            Assert.Equal(new[] { "MA", "KICHTHUOC" }, noLevel.Rows.Select(r => r.Tag).ToArray());
            Assert.Single(noLevel.Dividers);
            Assert.Equal(3, new[] { DoorTagRules.BlockName(full), DoorTagRules.BlockName(codeOnly), DoorTagRules.BlockName(noLevel) }.Distinct().Count());
            Assert.StartsWith(DoorTagRules.BlockPrefix, DoorTagRules.BlockName(full));
        }

        [Fact]
        public void Texts_Fill_Code_Size_And_Level()
        {
            DoorTagShape shape = DoorTagRules.Standard(true, true);

            Dictionary<string, string> texts = DoorTagRules.Texts(shape, new DoorTagValues(" D301 ", 980, 2400, 0));

            Assert.Equal("D301", texts["MA"]);
            Assert.Equal("980x2400", texts["KICHTHUOC"]);
            Assert.Equal("±0.000", texts["CAODO"]);
        }

        [Fact]
        public void Every_Tool_Preset_Builds_A_Shape_With_The_Code()
        {
            foreach (string symbol in DoorTagRules.Symbols)
            {
                DoorTagShape shape = DoorTagRules.Shape(new DoorTagLook { Symbol = symbol });
                Assert.Contains(shape.Rows, r => r.Tag == "MA");
                Assert.True(shape.HalfHeight > 0);
                Assert.Matches("^TPA_TAG_CUA_[A-Z0-9-]+$", DoorTagRules.BlockName(shape));
            }
        }

        [Fact]
        public void Changes_Skip_Text_The_User_Typed_By_Hand()
        {
            var wanted = new Dictionary<string, string> { ["MA"] = "D2", ["KICHTHUOC"] = "900x2200" };
            var current = new Dictionary<string, string> { ["MA"] = "CUA CHINH", ["KICHTHUOC"] = "800x2200" };
            var written = new Dictionary<string, string> { ["MA"] = "D1", ["KICHTHUOC"] = "800x2200" };

            Dictionary<string, string> changes = DoorTagRules.Changes(wanted, current, written);

            Assert.Equal(new[] { "KICHTHUOC" }, changes.Keys.ToArray()); // mã người dùng gõ tay giữ nguyên
            Assert.Empty(DoorTagRules.Changes(wanted, new Dictionary<string, string> { ["MA"] = "D2", ["KICHTHUOC"] = "900x2200" }, written));
        }

        [Theory]
        [InlineData("100", 100)]
        [InlineData("1/75", 75)]
        [InlineData("1:50", 50)]
        [InlineData(" 1 / 200 ", 200)]
        public void Scale_Parses_Free_Values(string text, double expected) => Assert.Equal(expected, DoorTagRules.ParseScale(text));

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("2/100")]
        [InlineData("0")]
        public void Bad_Scale_Is_Rejected(string text) => Assert.Null(DoorTagRules.ParseScale(text));

        [Fact]
        public void Own_Tag_Uses_Its_Own_Look_Shared_Tag_Follows_The_Drawing()
        {
            var shared = new DoorTagLook { Scale = 100 };
            var own = new DoorTagLink { Own = true, Look = new DoorTagLook { Scale = 50, ShowLevel = false } };

            Assert.Equal(50, DoorTagRules.Effective(own, shared).Scale);
            Assert.False(DoorTagRules.Effective(own, shared).ShowLevel);
            Assert.Equal(100, DoorTagRules.Effective(new DoorTagLink(), shared).Scale);
            Assert.Equal(100, DoorTagRules.ScaleOf(new DoorTagLook())); // chưa đặt = 1/100 (người dùng 09/12)
            Assert.Equal(50, DoorTagRules.ScaleOf(new DoorTagLook { Scale = 50 }));
        }

        [Fact]
        public void Scale_Presets_Are_The_User_List()
        {
            Assert.Equal(new double[] { 10, 20, 25, 50, 100, 200 }, DoorTagRules.ScalePresets);
            Assert.Equal("1/25", DoorTagRules.ScaleText(25));
        }

        [Theory]
        [InlineData(0.8, 0.8, 8, 10, 0.8)]     // vừa: giữ hệ số chuẩn
        [InlineData(0.8, 0.8, 12, 9, 0.6)]     // tràn: co theo tỷ lệ
        [InlineData(0.8, 0.6, 6, 10, 0.8)]     // chữ đã co, nay ngắn lại: về hệ số chuẩn
        [InlineData(0.8, 0.8, 40, 5, 0.4)]     // quá dài: không co dưới 0,4
        [InlineData(0.8, 0.8, 12, 0, 0.8)]     // không giới hạn
        public void Long_Text_Shrinks_To_Fit(double standard, double current, double measured, double room, double expected) =>
            Assert.Equal(expected, DoorTagRules.FitWidthFactor(standard, current, measured, room), 6);

        [Fact]
        public void Link_And_Look_Round_Trip()
        {
            var link = new DoorTagLink { DoorId = "o1", WallHandle = 42, Own = true, Look = new DoorTagLook { Scale = 75, Symbol = TagSymbolRules.PresetRectCode, ShowSize = false } };
            link.Written["MA"] = "D1";

            DoorTagLink back = DoorTagRules.Links.Unwrap(DoorTagRules.Links.Wrap(link));

            Assert.Equal("o1", back.DoorId);
            Assert.Equal(42, back.WallHandle);
            Assert.True(back.Own);
            Assert.Equal(75, back.Look!.Scale);
            Assert.Equal(TagSymbolRules.PresetRectCode, back.Look.Symbol);
            Assert.False(back.Look.ShowSize);
            Assert.True(back.Look.ShowLevel);
            Assert.Equal("D1", back.Written["ma"]);
            Assert.True(DoorTagRules.IsLink(DoorTagRules.Links.Wrap(link)));
            Assert.Equal(DoorTagRules.StandardSymbol, DoorTagRules.Looks.Unwrap(new DataEnvelope(DoorTagRules.LookType, 1, "{\"symbol\":\"la\"}")).Symbol);
        }

        [Fact]
        public void Tag_Goes_To_The_Side_Without_The_Leaf_Clear_Of_The_Wall()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            WallOpening door = WallOpening.CreateNew();
            door.Id = "d1";
            door.Station = 2000;
            door.Width = 900;
            door.Swing = OpeningSwing.Right;
            wall.Openings.Add(door);
            WallOpening other = WallOpening.CreateNew();
            other.Id = "d2";
            other.Station = 4500;
            wall.Openings.Add(other);

            Dictionary<string, Vector2> places = DoorTagRules.Places(new[] { wall }, new HashSet<string> { "d1" }, DoorTagRules.Standard(true, true), 100);

            Assert.Equal(new[] { "d1" }, places.Keys.ToArray()); // chỉ cửa đã quét
            Assert.Equal(2000, places["d1"].X, 3);
            Assert.True(System.Math.Abs(places["d1"].Y) >= 100 + 480); // mép vòng tròn (bán kính 480 ở 1/100) hở mặt tường
        }

        /// <summary>23/12: sửa một ký hiệu cửa → nó giữ cách hiện của chính nó, cỡ đang thấy; ký hiệu khác và cách hiện chung không đổi.</summary>
        [Fact]
        public void Editing_One_Tag_Starts_From_What_It_Shows()
        {
            var shared = new DoorTagLook { Scale = 100, ShowLevel = false };
            var link = new DoorTagLink();
            DoorTagLook look = DoorTagRules.MakeOwn(link, shared, 75);
            Assert.True(link.Own);
            Assert.Equal(75, look.Scale);
            Assert.False(look.ShowLevel);
            look.ShowSize = false;
            Assert.True(shared.ShowSize);
            Assert.Same(look, DoorTagRules.MakeOwn(link, shared, 50)); // đã sửa rồi: không chép lại
            Assert.Equal(75, look.Scale);
        }
    }
}
