using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>⟳ bộ tag: tag người dùng đã dời, xoay, xóa thì giữ; tag chưa ai đụng thì theo tường như trước (spec tags-v2 "Sửa tay").</summary>
    public class TagKeepingTests
    {
        private const double Text = 250;

        /// <summary>Bản vẽ thu nhỏ: các tag đang có + sổ của bộ tag; <see cref="Refresh"/> làm đúng những gì ⟳ được bảo.</summary>
        private sealed class Sheet
        {
            private long _next = 100;

            public Dictionary<long, TagPose> Tags { get; } = new Dictionary<long, TagPose>();

            public List<TagRecord> Records { get; set; } = new List<TagRecord>();

            public List<TagStray> Strays { get; } = new List<TagStray>();

            /// <summary>Số tag vừa bị đụng tới (dời, vẽ mới, xóa) ở lượt cuối.</summary>
            public int Touched { get; private set; }

            public TagKeepResult Refresh(IReadOnlyList<Wall> walls, bool again = false, IReadOnlyList<Wall>? outside = null, int lost = 0)
            {
                List<TagFace> faces = AnnotationRules.WallFaces(walls, w => w.TypeId!, Text).Concat(AnnotationRules.OpeningFaces(walls, o => "D1", Text)).ToList();
                return Apply(TagKeeper.Keep(Records, Tags, faces, AnnotationRules.WallTagSegments(outside ?? Array.Empty<Wall>()), Strays, again, lost));
            }

            private TagKeepResult Apply(TagKeepResult result)
            {
                Touched = result.Erase.Count;
                result.Erase.ForEach(h => Assert.True(Tags.Remove(h)));
                foreach (TagKept kept in result.Shown)
                {
                    if (kept.Record.Handle == 0)
                    {
                        kept.Record.Handle = _next++;
                        Tags[kept.Record.Handle] = kept.Record.Pose;
                        Touched++;
                    }
                    else if (kept.Moves)
                    {
                        Tags[kept.Record.Handle] = kept.Record.Pose;
                        Touched++;
                    }
                    else if (kept.Adopted)
                    {
                        TagStray stray = Strays.Single(s => s.Handle == kept.Record.Handle);
                        Tags[stray.Handle] = stray.Pose;
                        Strays.Remove(stray);
                    }

                    Assert.True(Tags[kept.Record.Handle].IsAt(kept.Record.Pose));
                }

                Records = result.Shown.Select(k => k.Record).Concat(result.Hidden).ToList();
                return result;
            }

            /// <summary>Người dùng dời một tag.</summary>
            public void Move(long handle, double dx, double dy, double turn = 0) => Tags[handle] = new TagPose(Tags[handle].At + new Vector2(dx, dy), Tags[handle].Rotation + turn);

            /// <summary>Tag duy nhất gần điểm này.</summary>
            public long At(double x, double y) => Tags.OrderBy(t => t.Value.At.DistanceTo(new Vector2(x, y))).First().Key;
        }

        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness = 100, string type = "T100")
        {
            Wall wall = Wall.CreateNew();
            wall.Id = id;
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.TypeId = type;
            return wall;
        }

        /// <summary>Phòng 5 × 4 m, một tường kín.</summary>
        private static Wall Room(double x = 0, double y = 0, string id = "phong")
        {
            Wall wall = Line(id, 0, 0, 1, 1);
            wall.Path = new List<WallVertex> { new WallVertex(x, y), new WallVertex(x + 5000, y), new WallVertex(x + 5000, y + 4000), new WallVertex(x, y + 4000) };
            wall.Closed = true;
            return wall;
        }

        private static void Same(TagPose expected, TagPose actual) => Assert.True(expected.IsAt(actual), $"cần {expected.At} {expected.Rotation:0.###}, có {actual.At} {actual.Rotation:0.###}");

        [Fact]
        public void Faces_Are_The_Tags_With_Their_Wall_Lines()
        {
            var walls = new List<Wall> { Room(), Line("vach", 2500, 0, 2500, 4000) };
            List<TagPlacement> tags = AnnotationRules.WallTags(walls, w => w.TypeId!, Text);
            List<TagFace> faces = AnnotationRules.WallFaces(walls, w => w.TypeId!, Text);
            Assert.Equal(tags.Select(t => (t.SourceId, t.At, t.Rotation)), faces.Select(f => (f.Main.SourceId, f.Auto.At, f.Auto.Rotation)));
            TagSegment line = faces.Single(f => f.Main.SourceId == "vach:0").Main;
            Assert.Equal((new Vector2(2500, 0), new Vector2(2500, 4000), 100.0), (line.Start, line.End, line.Thickness));
        }

        [Fact]
        public void A_Tag_Erased_With_An_Older_Version_Stays_Erased()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            long erased = sheet.At(2500, 3700);
            TagPose at = sheet.Tags[erased];
            sheet.Tags.Remove(erased);
            sheet.Records.RemoveAll(r => r.Handle == erased); // bản cũ: sổ lập từ các tag còn thấy, chỉ biết là thiếu một
            sheet.Refresh(new[] { Room() }, lost: 1);
            Assert.Equal(3, sheet.Tags.Count);
            Same(at, Assert.Single(sheet.Records, r => r.Hidden).Pose);
            sheet.Refresh(new[] { Room() });
            Assert.Equal(3, sheet.Tags.Count);
            sheet.Refresh(new[] { Room() }, again: true);
            Assert.Equal(4, sheet.Tags.Count);
        }

        [Fact]
        public void New_Walls_Of_An_Older_Drawing_Still_Get_Their_Tags()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            sheet.Records.RemoveAll(r => r.Handle == sheet.At(2500, 3700));
            sheet.Tags.Remove(sheet.At(2500, 3700));
            sheet.Refresh(new[] { Room(), Room(20000, 0, "phong-2") }, lost: 1); // thiếu một, chưa có tag năm: không đoán được cái nào đã xóa
            Assert.Equal(8, sheet.Tags.Count);
        }

        [Fact]
        public void Nothing_Changed_Touches_Nothing()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            Assert.Equal(4, sheet.Tags.Count);
            List<long> before = sheet.Tags.Keys.ToList();
            sheet.Refresh(new[] { Room() });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(before, sheet.Tags.Keys);
            Assert.All(sheet.Records, r => Assert.False(r.Hand));
        }

        [Fact]
        public void A_Moved_Tag_Stays_And_Then_Follows_Its_Wall()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            long tag = sheet.At(2500, 400);
            sheet.Move(tag, 1200, 150);
            TagPose hand = sheet.Tags[tag];
            sheet.Refresh(new[] { Room() });
            Assert.Equal(0, sheet.Touched);
            Same(hand, sheet.Tags[tag]);
            Assert.True(sheet.Records.Single(r => r.Handle == tag).Hand);

            sheet.Refresh(new[] { Room(3000, 1000) }); // cả phòng dời đi, tag không chọn cùng
            Same(new TagPose(hand.At + new Vector2(3000, 1000), hand.Rotation), sheet.Tags[tag]);
            Assert.Equal(4, sheet.Tags.Count);
        }

        [Fact]
        public void Wall_And_Tag_Moved_Together_Stay_Automatic()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            foreach (long handle in sheet.Tags.Keys.ToList())
            {
                sheet.Move(handle, 700, 0);
            }

            sheet.Refresh(new[] { Room(700) });
            Assert.Equal(0, sheet.Touched);
            Assert.All(sheet.Records, r => Assert.False(r.Hand));
        }

        [Fact]
        public void An_Untouched_Tag_Goes_To_The_New_Automatic_Place()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            sheet.Refresh(new[] { Line("a", 0, 0, 8000, 0) });
            Assert.Equal(4000, Assert.Single(sheet.Tags).Value.At.X, 6);
        }

        [Fact]
        public void A_Rotated_Tag_Keeps_Its_Angle()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 0, 0, Math.PI / 6);
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(Math.PI / 6, sheet.Tags[tag].Rotation, 6);
        }

        [Fact]
        public void An_Erased_Tag_Stays_Away_Until_The_Button_Is_Pressed_Again()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            long tag = sheet.At(2500, 400);
            TagPose place = sheet.Tags[tag];
            sheet.Tags.Remove(tag);
            sheet.Refresh(new[] { Room() });
            sheet.Refresh(new[] { Room(100) });
            Assert.Equal(3, sheet.Tags.Count);
            Assert.True(sheet.Records.Single(r => r.Handle == tag).Hidden);

            sheet.Refresh(new[] { Room(100) }, again: true);
            Assert.Equal(4, sheet.Tags.Count);
            Assert.Contains(sheet.Tags.Values, p => p.IsAt(new TagPose(place.At + new Vector2(100, 0), place.Rotation)));
            Assert.DoesNotContain(sheet.Records, r => r.Hidden);
        }

        [Fact]
        public void An_Erased_Tag_That_Comes_Back_Is_The_Same_Tag()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            long tag = sheet.At(2500, 400);
            TagPose place = sheet.Tags[tag];
            sheet.Tags.Remove(tag);
            sheet.Refresh(new[] { Room() });
            sheet.Tags[tag] = place; // OOPS
            sheet.Refresh(new[] { Room() });
            Assert.Equal(0, sheet.Touched);
            Assert.False(sheet.Records.Single(r => r.Handle == tag).Hidden);
        }

        [Theory]
        [InlineData(0, 6000, 3400)] // kéo dài đầu kia: tag ở yên
        [InlineData(1000, 4000, 3400)] // cắt ngắn đầu này: tag ở yên
        [InlineData(-2000, 4000, 3400)]
        [InlineData(0, 2000, 1700)] // chân tag rơi ra ngoài tường: chia theo tỷ lệ 3400 / 4000
        public void A_Hand_Placed_Tag_Stays_When_Its_Wall_Is_Stretched(double from, double to, double x)
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 1400, 0);
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            sheet.Refresh(new[] { Line("a", from, 0, to, 0) });
            Assert.Equal(x, sheet.Tags[tag].At.X, 3);
        }

        [Fact]
        public void A_Hand_Placed_Tag_Measures_From_The_End_That_Stayed()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, -1000, 0);
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            double gap = sheet.Tags[tag].At.Y;
            sheet.Refresh(new[] { Line("a", 0, 0, 0, 6000) }); // đầu kia kéo sang hướng khác và dài thêm
            Same(new TagPose(new Vector2(-gap, 1000), Math.PI / 2), sheet.Tags[tag]);
        }

        [Fact]
        public void A_Hand_Placed_Tag_Keeps_Its_Gap_To_The_Wall_Face()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 500, 100);
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            double y = sheet.Tags[tag].At.Y;
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0, 200) });
            Assert.Equal(y + 50, sheet.Tags[tag].At.Y, 6);
        }

        [Fact]
        public void A_Wall_Drawn_The_Other_Way_Round_Changes_Nothing_For_A_Hand_Placed_Tag()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 500, 100);
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0) });
            sheet.Refresh(new[] { Line("a", 4000, 0, 0, 0) });
            Assert.Equal(0, sheet.Touched);
        }

        [Fact]
        public void A_Wall_Cut_In_Two_Keeps_The_Tag_On_The_Piece_Under_It()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 1500, 0); // chân ở 4500
            TagPose hand = sheet.Tags[tag];
            sheet.Refresh(new[] { Line("a", 0, 0, 2000, 0), Line("b", 3000, 0, 6000, 0) });
            Same(hand, sheet.Tags[tag]);
            Assert.Equal("b:0", sheet.Records.Single(r => r.Handle == tag).SourceId);
            Assert.Equal(2, sheet.Tags.Count);
            Assert.Equal(1000, sheet.Tags.Single(t => t.Key != tag).Value.At.X, 6); // khúc kia chưa có tag → vẽ thêm
        }

        [Fact]
        public void A_Room_Split_Into_Four_Walls_Keeps_Its_Tags()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room() });
            sheet.Move(sheet.At(2500, 400), 900, 0);
            sheet.Refresh(new[] { Room() });
            sheet.Refresh(new[] { Line("phong", 0, 0, 5000, 0), Line("b", 5000, 0, 5000, 4000), Line("c", 5000, 4000, 0, 4000), Line("d", 0, 4000, 0, 0) });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(new[] { "b:0", "c:0", "d:0", "phong:0" }, sheet.Records.Select(r => r.SourceId).OrderBy(s => s, StringComparer.Ordinal));
        }

        [Fact]
        public void The_Tag_Of_A_Deleted_Wall_Goes_With_It()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 4000, 0), Line("b", 0, 3000, 4000, 3000) });
            long tag = sheet.At(2000, 400);
            sheet.Move(tag, 300, 0);
            sheet.Refresh(new[] { Line("b", 0, 3000, 4000, 3000) });
            Assert.False(sheet.Tags.ContainsKey(tag));
            Assert.Single(sheet.Records);
        }

        [Fact]
        public void Two_Walls_Joined_Into_One_Face_Need_One_Automatic_Tag()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 2000, 0), Line("b", 3000, 0, 6000, 0) });
            Assert.Equal(2, sheet.Tags.Count);
            sheet.Refresh(new[] { Line("a", 0, 0, 3000, 0), Line("b", 3000, 0, 6000, 0) });
            Assert.Single(sheet.Tags);

            // Tag người dùng tự đặt thì ở lại, tag tự động nhường chỗ.
            sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 2000, 0), Line("b", 3000, 0, 6000, 0) });
            long hand = sheet.At(1000, 0);
            sheet.Move(hand, -400, 0);
            sheet.Refresh(new[] { Line("a", 0, 0, 3000, 0), Line("b", 3000, 0, 6000, 0) });
            Assert.Equal(hand, Assert.Single(sheet.Tags).Key);
        }

        [Fact]
        public void Tags_Copied_With_The_Plan_Are_Taken_Over()
        {
            var first = new Sheet();
            first.Refresh(new[] { Room() });
            first.Move(first.At(2500, 400), 800, 0);

            // Cả mặt bằng chép sang phải 20 m, bấm Tag tường trên bản chép: bộ mới, không vẽ thêm tag nào.
            var second = new Sheet();
            long copy = 900;
            foreach (KeyValuePair<long, TagPose> tag in first.Tags)
            {
                second.Strays.Add(new TagStray(copy++, new TagPose(tag.Value.At + new Vector2(20000, 0), tag.Value.Rotation), "phong:0", tag.Key));
            }

            second.Refresh(new[] { Room(20000, 0, "chep") }, again: true);
            Assert.Equal(0, second.Touched);
            Assert.Equal(new long[] { 900, 901, 902, 903 }, second.Tags.Keys.OrderBy(k => k));
            Assert.Single(second.Records, r => r.Hand);
        }

        [Fact]
        public void A_Copy_Beside_The_Wall_Is_One_More_Tag_Of_It()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            long tag = sheet.Tags.Keys.Single();
            TagPose copy = new TagPose(sheet.Tags[tag].At + new Vector2(1500, 0), 0);
            sheet.Strays.Add(new TagStray(900, copy, "a:0", tag));
            sheet.Strays.Add(new TagStray(901, new TagPose(new Vector2(1000, 9000), 0), "a:0", tag)); // chép ra chỗ trống: chữ riêng của người dùng
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(new long[] { tag, 900 }, sheet.Tags.Keys);
            Assert.Equal(901, Assert.Single(sheet.Strays).Handle);

            sheet.Refresh(new[] { Line("a", 0, 500, 6000, 500) }); // tường dời: cả hai tag theo
            Same(new TagPose(copy.At + new Vector2(0, 500), 0), sheet.Tags[900]);
            Assert.Equal(2, sheet.Tags.Count);
            sheet.Tags.Remove(tag); // xóa tag tự động: còn tag kia, bấm nút tag cũng không vẽ thêm
            sheet.Refresh(new[] { Line("a", 0, 500, 6000, 500) }, again: true);
            Assert.Equal(900, Assert.Single(sheet.Tags).Key);
        }

        [Fact]
        public void A_Tag_Of_Another_Set_Is_Only_Taken_Along_With_Its_Wall()
        {
            var sheet = new Sheet();
            TagPose beside = AnnotationRules.WallFaces(new[] { Line("a", 0, 0, 6000, 0) }, w => w.TypeId!, Text).Single().Auto;
            sheet.Strays.Add(new TagStray(900, beside, "b:0", 900, owned: true)); // hai mặt bằng chồng nhau: tag của bộ kia
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            Assert.DoesNotContain(900, sheet.Tags.Keys);
            Assert.Single(sheet.Strays);
        }

        [Fact]
        public void A_Tag_Put_Back_On_The_Automatic_Place_Is_Automatic_Again()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 800, 0);
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            Assert.True(sheet.Records.Single().Hand);
            sheet.Move(tag, -800, 0);
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            Assert.False(sheet.Records.Single().Hand);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)] // MIRROR giữ bản gốc
        public void A_Copied_Plan_Keeps_What_The_User_Did_To_Its_Tags(bool mirrored)
        {
            var first = new Sheet();
            first.Refresh(new[] { Room() });
            long moved = first.At(2500, 400), erased = first.At(400, 2000);
            first.Move(moved, 800, 0);
            first.Tags.Remove(erased);
            first.Refresh(new[] { Room() });
            long typed = first.At(2500, 3600);
            first.Records.Single(r => r.Handle == typed).SetText("MA", "VÁCH KÍNH");

            // Cả bản vẽ chép đi, kể cả bộ tag: tường chép mang mã mới, tag chép ghi handle tag gốc.
            var map = new PlanarMap(Vector2.Zero, new Vector2(20000, 1000), mirrored ? Math.PI : 0, 1, mirrored);
            var set = new AnnotationSet { Id = "goc", GridHandle = 5, Self = 7, Records = first.Records.Select(r => r.Clone()).ToList() };
            set.Rehome(6, map);
            Assert.NotEqual("goc", set.Id);
            Assert.Equal((6L, 0L), (set.GridHandle, set.Self));
            Assert.All(set.Records, r => Assert.True(r.IsCarried)); // còn ghi handle tag gốc, của bộ kia
            var second = new Sheet { Records = set.Records };
            foreach (KeyValuePair<long, TagPose> tag in first.Tags)
            {
                double turn = map.Angle(tag.Value.Rotation);
                second.Strays.Add(new TagStray(tag.Key + 900, new TagPose(map.Apply(tag.Value.At), mirrored ? AnnotationRules.Readable(turn) : turn), "phong:0", tag.Key));
            }

            Wall copy = Room();
            copy.Id = "chep";
            copy.Path = copy.Path.Select(v => map.Apply(new Vector2(v.X, v.Y))).Select(p => new WallVertex(p.X, p.Y)).ToList();
            second.Refresh(new[] { copy });
            Assert.Equal(0, second.Touched);
            Assert.Equal(3, second.Tags.Count);
            Assert.True(second.Records.Single(r => r.Handle == moved + 900).Hand);
            Assert.StartsWith("chep:", second.Records.Single(r => r.Hidden).SourceId);
            Assert.Equal("VÁCH KÍNH", second.Records.Single(r => r.Handle == typed + 900).TextFor("MA"));
            Assert.DoesNotContain(second.Records, r => r.IsCarried);
        }

        [Theory]
        [InlineData(1500, 0, 1)] // cắt rồi dán        [Theory]
        [InlineData(1500, 0, 1)] // cắt rồi dán ngay bên tường: vẫn là tag đó
        [InlineData(1500, 9000, 0)] // dán ra chỗ khác: nét riêng của người dùng, tường coi như đã bỏ tag
        public void Cut_And_Pasted(double dx, double dy, int tags)
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Strays.Add(new TagStray(900, new TagPose(sheet.Tags[tag].At + new Vector2(dx, dy), 0), "a:0", tag));
            sheet.Tags.Remove(tag);
            sheet.Refresh(new[] { Line("a", 0, 0, 6000, 0) });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(tags, sheet.Tags.Count);
            Assert.Equal(tags == 0, Assert.Single(sheet.Records).Hidden);
        }

        [Fact]
        public void A_Wall_Dragged_Out_Of_The_Plan_Keeps_Its_Tag()
        {
            var sheet = new Sheet();
            sheet.Refresh(new[] { Room(), Line("a", 1000, 2000, 4000, 2000) });
            long tag = sheet.At(2500, 2400);
            TagPose place = sheet.Tags[tag];
            sheet.Refresh(new[] { Room() }, outside: new[] { Line("a", 31000, 2000, 34000, 2000) });
            Same(new TagPose(place.At + new Vector2(30000, 0), place.Rotation), sheet.Tags[tag]);

            // Mặt bằng bên kia có bộ tag riêng: nhận luôn tag này, không vẽ thêm.
            var other = new Sheet();
            other.Strays.Add(new TagStray(tag, sheet.Tags[tag], "a:0", tag));
            other.Refresh(new[] { Line("a", 31000, 2000, 34000, 2000) });
            Assert.Equal(0, other.Touched);
            Assert.Equal(tag, Assert.Single(other.Tags).Key);
        }

        [Fact]
        public void A_Set_From_An_Older_Version_Keeps_What_The_User_Moved_Since()
        {
            // Bộ cũ không có sổ: chỉ biết mã nguồn + chỗ tool ghi lần cuối (vân tay).
            List<TagFace> faces = AnnotationRules.WallFaces(new[] { Room() }, w => w.TypeId!, Text);
            var sheet = new Sheet();
            foreach (TagFace face in faces)
            {
                sheet.Records.Add(new TagRecord { Handle = 10 + sheet.Records.Count, SourceId = face.Main.SourceId, Pose = face.Auto, Auto = face.Auto });
                sheet.Tags[sheet.Records.Last().Handle] = face.Auto;
            }

            sheet.Move(11, 0, 600);
            sheet.Refresh(new[] { Room() });
            Assert.Equal(0, sheet.Touched);
            Assert.Equal(11, Assert.Single(sheet.Records, r => r.Hand).Handle);
            Assert.All(sheet.Records, r => Assert.True(r.IsBound));
        }

        [Fact]
        public void A_Tag_The_Partner_Erased_Before_The_Upgrade_Stays_Away()
        {
            // Bộ cũ chỉ nhớ mã nguồn của tag đã bỏ, không biết nó từng đứng đâu.
            var sheet = new Sheet { Records = { new TagRecord { SourceId = "phong:2", Hidden = true } } };
            sheet.Refresh(new[] { Room() });
            sheet.Refresh(new[] { Room() });
            Assert.Equal(3, sheet.Tags.Count);
            TagRecord hidden = sheet.Records.Single(r => r.Hidden);
            Assert.True(hidden.IsBound);
            Assert.Equal(2500, hidden.Pose.At.X, 6);
        }

        [Fact]
        public void A_Door_Tag_Follows_Its_Door_And_Goes_With_It()
        {
            Wall Wall(double station, double width = 900)
            {
                Wall wall = Line("a", 0, 0, 6000, 0);
                wall.TypeId = string.Empty; // chỉ xét tag cửa
                if (station > 0)
                {
                    wall.Openings.Add(new WallOpening { Id = "cua", Station = station, Width = width, Height = 2200 });
                }

                return wall;
            }

            var sheet = new Sheet();
            sheet.Refresh(new[] { Wall(2000) });
            long tag = sheet.Tags.Keys.Single();
            sheet.Move(tag, 100, 200);
            TagPose hand = sheet.Tags[tag];
            sheet.Refresh(new[] { Wall(2000) });
            sheet.Refresh(new[] { Wall(3500) }); // cửa trượt dọc tường: tag đi theo cửa
            Same(new TagPose(hand.At + new Vector2(1500, 0), hand.Rotation), sheet.Tags[tag]);
            sheet.Refresh(new[] { Wall(0) });
            Assert.Empty(sheet.Tags);
        }

        [Fact]
        public void The_Grid_Moved_Alone_Leaves_Tags_And_Walls_Where_They_Are()
        {
            // Toạ độ lưới của tường đổi, chỗ thật thì không: mặt tag tính theo lưới rồi đặt về chỗ thật phải trùng.
            Wall local = Room(-1500, -800);
            TagFace moved = AnnotationRules.WallFaces(new[] { local }, w => w.TypeId!, Text)[0].Placed(new Vector2(1500, 800), 0);
            TagFace still = AnnotationRules.WallFaces(new[] { Room() }, w => w.TypeId!, Text)[0];
            Same(still.Auto, moved.Auto);
            Assert.True(still.Main.Start.DistanceTo(moved.Main.Start) < 1e-6);
            TagFace turned = AnnotationRules.WallFaces(new[] { Room() }, w => w.TypeId!, Text)[1].Placed(new Vector2(100, 0), Math.PI / 2);
            Assert.True(turned.Main.Start.DistanceTo(new Vector2(100, 5000)) < 1e-6);
        }

        [Fact]
        public void Texts_The_User_Typed_Are_Kept_By_Name()
        {
            var record = new TagRecord();
            record.SetText("ma", "T1A");
            Assert.Equal("T1A", record.TextFor("MA"));
            Assert.Null(record.TextFor("DAY"));
            TagRecord copy = record.Clone();
            record.SetText("MA", null);
            Assert.Null(record.Texts);
            Assert.Equal("T1A", copy.TextFor("MA"));
        }

        [Fact]
        public void A_Text_The_User_Typed_Stays_Until_It_Matches_The_Wall_Again()
        {
            var record = new TagRecord();
            List<TagRowContent> Rows(string code) => new List<TagRowContent> { new TagRowContent(code, 1, "MA", "Mã"), new TagRowContent("100", 0.7, "DAY", "Dày") };
            var written = new Dictionary<string, string> { ["MA"] = "T100", ["DAY"] = "100" };
            record.ReadTexts(written, new Dictionary<string, string> { ["MA"] = "T1A", ["DAY"] = "100", ["KHAC"] = "x" });
            Assert.Equal(new[] { "T1A", "100" }, record.Rows(Rows("T100")).Select(r => r.Text));
            Assert.Equal(new[] { "T1A", "100" }, record.Rows(Rows("T200")).Select(r => r.Text));
            Assert.Equal(0.7, record.Rows(Rows("T200"))[1].Scale);

            // Gõ lại đúng mã của tường: từ đó lại theo tường.
            record.ReadTexts(new Dictionary<string, string> { ["MA"] = "T1A" }, new Dictionary<string, string> { ["MA"] = "T200" });
            Assert.Equal("T200", record.Rows(Rows("T200"))[0].Text);
            Assert.Null(record.Texts);
            Assert.Equal("T300", record.Rows(Rows("T300"))[0].Text);
        }

        [Fact]
        public void The_Set_Remembers_Its_Records()
        {
            var set = new AnnotationSet();
            set.Records.Add(new TagRecord { Handle = 77, SourceId = "a:0", Pose = new TagPose(new Vector2(1, 2), 3), Hand = true });
            AnnotationSet read = AnnotationStorage.TagSets.Unwrap(AnnotationStorage.TagSets.Wrap(set));
            TagRecord record = Assert.Single(read.Records);
            Assert.Equal((77L, "a:0", true, false), (record.Handle, record.SourceId, record.Hand, record.Hidden));
            Assert.Equal(new Vector2(1, 2), record.Pose.At);
        }
    }
}
