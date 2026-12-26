using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Chọn cả dải chỉ rồi JOIN: AutoCAD nối mép với nét đầu chỉ, nét lưng thành một nét lẫn lộn; tool đưa mép về và gộp các dải nối đầu nhau.</summary>
    public class MoldingJoinTests
    {
        /// <summary>CT1 rộng 60: gân cách tường 6, 12, 54.</summary>
        private static CeilingMolding Molding(bool wallLeft, MoldingEndCut? ends = null)
        {
            var molding = new CeilingMolding { Id = "m", Kind = MoldingKinds.Plan, Profile = MoldingProfiles.BuiltIn.First(p => p.Code == "CT1"), Width = 60, Height = 80, WallLeft = wallLeft };
            molding.Ends = ends ?? new MoldingEndCut(MoldingEndCut.Miter, MoldingEndCut.Miter);
            return molding;
        }

        private static List<BulgePoint> Path(params double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new BulgePoint(new Vector2(xy[2 * i], xy[(2 * i) + 1]), 0)).ToList();

        private static MoldingPiece Piece(CeilingMolding molding, params double[] xy) => new MoldingPiece(molding, Path(xy), false);

        /// <summary>Dải sau lệnh nối: các nét đang có, mỗi nét một mã.</summary>
        private static MoldingPiece After(MoldingPiece before, IEnumerable<(IReadOnlyList<BulgePoint> Path, bool Closed)> lines, params string[] gone) =>
            new MoldingPiece(before.Molding, before.Edge, before.Closed, lines.Select((l, i) => new MoldingPartNow(i + 1, l.Path, l.Closed)), gone);

        /// <summary>Mọi nét của dải trừ các vai trong <paramref name="without"/> (mép là vai "mép").</summary>
        private static List<(IReadOnlyList<BulgePoint> Path, bool Closed)> Lines(MoldingPiece piece, params string[] without) =>
            MoldingEditRules.PartsOf(piece.Molding, piece.Edge, piece.Closed).Select(p => (p.Role, p.Shape, p.Closed)).Prepend(("mép", piece.Edge, piece.Closed))
                .Where(p => !without.Contains(p.Item1)).Select(p => (p.Item2, p.Item3)).ToList();

        private static string Text(IEnumerable<BulgePoint> path) => string.Join(" ", path.Select(p => $"{p.Point.X:0.##},{p.Point.Y:0.##}"));

        [Theory]
        [InlineData("JOIN", true)]
        [InlineData("_.join", true)]
        [InlineData("PEDIT", true)]
        [InlineData("-PEDIT", true)]
        [InlineData("BREAK", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Join_Commands(string? command, bool expected) => Assert.Equal(expected, MoldingEditRules.IsJoin(command));

        [Fact]
        public void Two_Pieces_Cut_At_One_Point_Become_One()
        {
            MoldingPiece left = Piece(Molding(true, new MoldingEndCut(MoldingEndCut.Miter, MoldingEndCut.Square)), 0, 0, 2000, 0);
            MoldingPiece right = Piece(Molding(true, new MoldingEndCut(MoldingEndCut.Square, MoldingEndCut.Miter)), 2000, 0, 5000, 0);
            MoldingChain chain = Assert.Single(MoldingEditRules.Chain(new[] { left, right }));
            Assert.Equal(new[] { 0, 1 }, chain.Members);
            Assert.Equal("0,0 5000,0", Text(chain.Edge)); // không để lại đỉnh thừa ở chỗ nối
            Assert.False(chain.Closed);
            Assert.Equal(MoldingEndCut.Miter, chain.Ends.Start);
            Assert.Equal(MoldingEndCut.Miter, chain.Ends.End);
        }

        [Fact]
        public void Pieces_Drawn_One_After_Another_Join_Where_Their_Walls_Meet()
        {
            // Đầu vát: mép dừng cách nhau 120, mặt tường chạm nhau ở 2060.
            MoldingChain chain = Assert.Single(MoldingEditRules.Chain(new[] { Piece(Molding(true), 0, 0, 2000, 0), Piece(Molding(true), 2120, 0, 4000, 0) }));
            Assert.Equal("0,0 4000,0", Text(chain.Edge));
        }

        [Fact]
        public void Pieces_On_Two_Walls_Meet_In_The_Corner()
        {
            // Tường ngang y = 0 từ 0 tới 3000, tường đứng x = 3000 từ 0 tới 2000; chỉ ở phía trên, bên trái. Hai dải vẽ ngược chiều nhau.
            CeilingMolding low = Molding(false), side = Molding(true);
            MoldingPiece a = Piece(low, 60, 60, 2940, 60), b = Piece(side, 2940, 1940, 2940, 60);
            MoldingChain chain = Assert.Single(MoldingEditRules.Chain(new[] { a, b }));
            Assert.Equal("60,60 2940,60 2940,1940", Text(chain.Edge)); // cùng chiều với dải đầu
            CeilingMolding joined = low.Clone();
            joined.Ends = chain.Ends;
            Assert.Contains(MoldingEditRules.PartsOf(joined, chain.Edge, false), p => MoldingRoles.IsCorner(p.Role) && p.Shape[1].Point.IsEqualTo(new Vector2(3000, 0), 0.1));

            chain = Assert.Single(MoldingEditRules.Chain(new[] { b, a }));
            Assert.Equal("2940,1940 2940,60 60,60", Text(chain.Edge));
        }

        [Fact]
        public void Pieces_All_Around_Close_Into_A_Ring()
        {
            MoldingPiece a = Piece(Molding(false, new MoldingEndCut(MoldingEndCut.Square, MoldingEndCut.Square)), 2000, 60, 3940, 60, 3940, 2940, 2000, 2940);
            MoldingPiece b = Piece(Molding(false, new MoldingEndCut(MoldingEndCut.Square, MoldingEndCut.Square)), 2000, 2940, 60, 2940, 60, 60, 2000, 60);
            MoldingChain chain = Assert.Single(MoldingEditRules.Chain(new[] { a, b }));
            Assert.True(chain.Closed);
            Assert.Equal(13520, MoldingRules.Length(chain.Edge.Select(p => p.Point).ToList(), true), 1);
        }

        [Fact]
        public void Only_Pieces_That_Belong_Together_Join()
        {
            MoldingPiece piece = Piece(Molding(true), 0, 0, 2000, 0);
            CeilingMolding big = Molding(true);
            big.Width = 90;
            big.Height = 120;
            Assert.Equal(2, MoldingEditRules.Chain(new[] { piece, Piece(big, 2150, -30, 4000, -30) }).Count); // khác cỡ
            Assert.Equal(2, MoldingEditRules.Chain(new[] { piece, Piece(Molding(true), 2320, 0, 4000, 0) }).Count); // hở 200
            Assert.Equal(2, MoldingEditRules.Chain(new[] { piece, Piece(Molding(false), 2120, 120, 4000, 120) }).Count); // tường khác phía
            MoldingChain alone = MoldingEditRules.Chain(new[] { new MoldingPiece(Molding(false), Path(60, 60, 3940, 60, 3940, 2940, 60, 2940), true), piece })[0];
            Assert.True(alone.Closed);
            Assert.Equal("60,60 3940,60 3940,2940 60,2940", Text(alone.Edge));
        }

        [Fact]
        public void Two_Mitred_Pieces_Are_Complete_When_Only_The_First_One_Was_Joined()
        {
            // Hai dải vẽ riêng, đầu vát (đo 26/12): AutoCAD nối mép + hai nét đầu + nét lưng của dải thứ nhất thành một vòng, dải thứ hai không đụng tới.
            MoldingPiece left = Piece(Molding(true), 0, 0, 2000, 0), right = Piece(Molding(true), 2120, 0, 4000, 0);
            List<(IReadOnlyList<BulgePoint> Path, bool Closed)> mixed = Lines(left, "mép", MoldingRoles.Start, MoldingRoles.End, MoldingRoles.Back);
            mixed.Add((Path(0, 0, -60, 60, 2060, 60, 2000, 0), true));
            Assert.Equal(new[] { 0, 1 }, MoldingEditRules.Complete(new[] { After(left, mixed), After(right, Lines(right)) }));
        }

        [Fact]
        public void Ribs_Joined_Into_The_Other_Piece_Still_Count()
        {
            // Dải bị cắt đôi rồi nối lại: gân của hai khúc thành một nét, thuộc khúc thứ nhất; khúc thứ hai còn mép và nét lưng.
            MoldingPiece left = Piece(Molding(true, new MoldingEndCut(MoldingEndCut.Miter, MoldingEndCut.Square)), 0, 0, 2000, 0);
            MoldingPiece right = Piece(Molding(true, new MoldingEndCut(MoldingEndCut.Square, MoldingEndCut.Miter)), 2000, 0, 4000, 0);
            List<(IReadOnlyList<BulgePoint> Path, bool Closed)> joined = Lines(left, "r0", "r1", "r2");
            joined.AddRange(MoldingEditRules.PartsOf(Molding(true), Path(0, 0, 4000, 0), false).Where(p => MoldingRoles.IsRib(p.Role)).Select(p => (p.Shape, p.Closed)));
            MoldingPiece a = After(left, joined), b = After(right, Lines(right, "r0", "r1", "r2"));
            Assert.Equal(new[] { 0, 1 }, MoldingEditRules.Complete(new[] { a, b }));
            Assert.Empty(MoldingEditRules.Complete(new[] { a })); // khúc kia không được chọn: gân của khúc này nay có đoạn không phải của nó
            Assert.Empty(MoldingEditRules.Complete(new[] { b })); // gân của nó không còn trong nét nào của nó
        }

        [Fact]
        public void A_Piece_Joined_With_The_Users_Own_Line_Is_Left_Alone()
        {
            MoldingPiece piece = Piece(Molding(true), 0, 0, 2000, 0), other = Piece(Molding(true), 2120, 0, 4000, 0);
            List<(IReadOnlyList<BulgePoint> Path, bool Closed)> mixed = Lines(piece, "mép", MoldingRoles.Start, MoldingRoles.Back);
            mixed.Add((Path(2000, 0, 0, 0, -60, 60, 2060, 60, 2060, 900), false)); // nét lưng nối tiếp một nét của người dùng
            Assert.Equal(new[] { 1 }, MoldingEditRules.Complete(new[] { After(piece, mixed), After(other, Lines(other)) }));

            // Nét của người dùng đứng trước: nó nuốt mép, dải không còn nét nào chứa mép.
            Assert.Empty(MoldingEditRules.Complete(new[] { After(piece, Lines(piece, "mép")) }));
        }

        [Fact]
        public void Lines_The_User_Had_Removed_Are_Not_Missed()
        {
            MoldingPiece piece = Piece(Molding(true), 0, 0, 2000, 0);
            Assert.Empty(MoldingEditRules.Complete(new[] { After(piece, Lines(piece, "r1")) }));
            Assert.Equal(new[] { 0 }, MoldingEditRules.Complete(new[] { After(piece, Lines(piece, "r1"), "r1") }));
        }

        [Fact]
        public void Lines_Already_In_Place_Stay_And_The_Mixed_Line_Goes()
        {
            CeilingMolding left = Molding(true, new MoldingEndCut(MoldingEndCut.Miter, MoldingEndCut.Square)), joined = Molding(true);
            MoldingPiece was = Piece(left, 0, 0, 2000, 0);
            List<BulgePoint> edge = Path(0, 0, 5000, 0);
            List<MoldingPart> places = MoldingEditRules.PartsOf(joined, edge, false);
            var parts = new List<MoldingPartNow>
            {
                new MoldingPartNow(1, places.Single(p => p.Role == "r0").Shape, false), // hai khúc gân AutoCAD đã nối thành một
                new MoldingPartNow(2, places.Single(p => p.Role == "r2").Shape, false),
                new MoldingPartNow(3, null, false), // nét đầu chỉ bị nuốt
                new MoldingPartNow(4, Path(0, 0, -60, 60, 5060, 60, 5000, 0), true), // mép + đầu chỉ + nét lưng thành một vòng
                new MoldingPartNow(5, Path(2000, 0, 2000, 60), false), // nét đầu chỉ ở chỗ vừa nối
            };
            MoldingEdit edit = MoldingEditRules.Relay(joined, edge, false, was, new[] { "r1" }, parts);
            Assert.Equal(1, edit.Kept["r0"]);
            Assert.Equal(2, edit.Kept["r2"]);
            Assert.Equal(4, edit.Kept["a"]); // vòng lẫn lộn được nắn lại làm một nét còn thiếu
            Assert.Equal(new[] { "r1" }, edit.Gone); // gân người dùng đã xóa từ trước
            Assert.Equal(new long[] { 5 }, edit.Extra);
            Assert.Empty(edit.Own);
            Assert.False(edit.Lost);
        }

        [Fact]
        public void A_Corner_Line_The_User_Removed_Stays_Removed_After_Joining()
        {
            MoldingPiece was = Piece(Molding(true, new MoldingEndCut(MoldingEndCut.Miter, MoldingEndCut.Square)), 0, 0, 2000, 0, 2000, -1000);
            List<BulgePoint> edge = Path(-1000, -1000, -1000, 0, 2000, 0, 2000, -1000, 4000, -1000); // nối thêm khúc ở cả hai đầu: góc cũ nay là góc thứ hai
            List<string> corners = MoldingEditRules.PartsOf(Molding(true), edge, false).Where(p => MoldingRoles.IsCorner(p.Role) && p.Shape[0].Point.IsEqualTo(new Vector2(2000, 0), 0.1)).Select(p => p.Role).ToList();
            MoldingEdit edit = MoldingEditRules.Relay(Molding(true), edge, false, was, new[] { "c0", "b" }, new List<MoldingPartNow>());
            Assert.Equal(corners, edit.Gone); // nét đầu chỉ cũ nay nằm giữa dải: không còn vai nào
            Assert.NotEqual("c0", Assert.Single(corners));
        }
    }
}
