using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionCeilingsTests
    {
        private const double T = 10;

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        internal static SectionCeiling Of(params double[][] spans) => new SectionCeiling
        {
            Spans = spans.Select(s => new SectionCeilingSpan(s[0], s.Length > 1 ? s[1] : 0, s.Length > 2 ? s[2] : 0, s.Length > 3 ? s[3] : 0)).ToList(),
        };

        internal static string Text(IEnumerable<SectionCeilingSpan> spans) => string.Join(" ", spans.Select(s =>
            FormattableString.Invariant($"{s.Width:0.##}^{s.Raise:0.##}") + (s.Cove > 0 ? FormattableString.Invariant($"~{s.Cove:0.##}/{s.Lip:0.##}") : string.Empty)));

        /// <summary>Giật cấp giữa phòng rộng 2765, rìa 600, máng 150, gờ 60.</summary>
        internal static SectionCeiling Step() => Of(new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d });

        public static TheoryData<string, SectionCeiling> Every() => new TheoryData<string, SectionCeiling>
        {
            { "2765^0", Of(new[] { 2765d }) },
            { "600^0~150/60 1565^100~150/60 600^0", Step() },
            { "600^0 1565^100 600^0", Of(new[] { 600d }, new[] { 1565d, 100 }, new[] { 600d }) },
            { "600^0~150/0 2165^100", Of(new[] { 600d, 0, 150 }, new[] { 2165d, 100 }) },
            { "200^150 2565^0", Of(new[] { 200d, 150 }, new[] { 2565d }) },
            { "2565^0 200^150", Of(new[] { 2565d }, new[] { 200d, 150 }) },
            { "1300^0~150/60 150^200~150/60 1315^0", Of(new[] { 1300d, 0, 150, 60 }, new[] { 150d, 200, 150, 60 }, new[] { 1315d }) },
            { "150^200~150/60 2615^0", Of(new[] { 150d, 200, 150, 60 }, new[] { 2615d }) },
            { "600^100~150/60 1565^0~150/60 600^100", Of(new[] { 600d, 100, 150, 60 }, new[] { 1565d, 0, 150, 60 }, new[] { 600d, 100 }) },
            { "500^0~150/60 500^100~120/50 1000^200~120/50 500^100~150/60 500^0", Of(new[] { 500d, 0, 150, 60 }, new[] { 500d, 100, 120, 50 }, new[] { 1000d, 200, 120, 50 }, new[] { 500d, 100, 150, 60 }, new[] { 500d }) },
        };

        [Theory]
        [MemberData(nameof(Every))]
        public void Outline_ReadsBack_ToTheSameNumbers_HoweverItWasMoved(string text, SectionCeiling ceiling)
        {
            List<Vector2> outline = SectionCeilings.Outline(ceiling, T);
            Assert.True(Polyline2.SignedArea(outline) > 0);
            Assert.False(CrossesItself(outline), text);
            foreach (Func<Vector2, Vector2> move in Moves())
            {
                List<Vector2> moved = outline.Select(move).ToList();
                (List<SectionCeilingSpan> spans, double thickness) = SectionCeilings.Read(moved)!.Value;
                Assert.Equal(text, Text(spans));
                Assert.Equal(T, thickness, 3);

                // Vân hình lưu trên bản vẽ làm tròn 0,01 mm: hình đã xoay vẫn phải đọc lại được.
                Assert.NotNull(SectionCeilings.Read(moved.Select(p => P(Math.Round(p.X, 2), Math.Round(p.Y, 2))).ToList()));
            }
        }

        [Fact]
        public void Widths_AreMeasuredBetweenTheEdgesSeenFromBelow()
        {
            List<Vector2> outline = SectionCeilings.Outline(Step(), T);
            Assert.Contains(outline, p => p.IsEqualTo(P(600, 0)));        // mép rìa trái
            Assert.Contains(outline, p => p.IsEqualTo(P(600, 70)));       // đầu gờ: 10 dày tấm + 60
            Assert.Contains(outline, p => p.IsEqualTo(P(450, 110)));      // lưng tấm đứng: lùi 150 sau mép
            Assert.Contains(outline, p => p.IsEqualTo(P(2165, 0)));       // mép rìa phải
            Assert.Equal(0, outline.Min(p => p.X), 6);
            Assert.Equal(2765, outline.Max(p => p.X), 6);
            Assert.Equal(110, outline.Max(p => p.Y), 6);
        }

        [Fact]
        public void Area_IsBoardsPlusPlatesPlusLips()
        {
            // Rìa 2×600, tấm cao phủ tới lưng hai tấm đứng (1565 + 2×150), hai tấm đứng cao 90 (trên mặt máng), hai gờ 60.
            double expected = (1200 + 1865) * T + (2 * 90 * T) + (2 * 60 * T);
            Assert.Equal(expected, Polyline2.SignedArea(SectionCeilings.Outline(Step(), T)), 3);
        }

        [Fact]
        public void Numbers_ThatDoNotFit_AreTrimmed_NotRefused()
        {
            // Gờ cao hơn bậc, máng rộng hơn rìa, bậc thấp hơn bề dày tấm: hình vẫn vẽ được, không tự cắt.
            foreach (SectionCeiling odd in new[]
            {
                Of(new[] { 600d, 0, 150, 400 }, new[] { 1565d, 100, 150, 400 }, new[] { 600d }),
                Of(new[] { 100d, 0, 300, 60 }, new[] { 1565d, 100, 300, 60 }, new[] { 100d }),
                Of(new[] { 600d, 0, 150, 60 }, new[] { 1565d, 6, 150, 60 }, new[] { 600d }),
                Of(new[] { 600d, 100, 400, 60 }, new[] { 300d, 0, 400, 60 }, new[] { 600d, 100 }),
                Of(new[] { 600d, 100 }, new[] { 15d }, new[] { 600d, 100 }),
                Of(new[] { 5d, 0, 150, 60 }, new[] { 1500d, 100 }),
                Of(new[] { 0d, 0, 150, 60 }, new[] { 1500d, 100, 150, 60 }, new[] { 300d }),
            })
            {
                double width = SectionCeilings.WidthOf(odd);
                List<Vector2> outline = SectionCeilings.Outline(odd, T);
                Assert.False(CrossesItself(outline));
                Assert.Equal(width, outline.Max(p => p.X), 6);
                Assert.NotNull(SectionCeilings.Read(outline));
            }
        }

        [Fact]
        public void OtherShapes_AreNotACeiling()
        {
            Assert.Null(SectionCeilings.Read(null));
            Assert.Null(SectionCeilings.Read(new[] { P(0, 0), P(100, 0), P(100, 10) }));
            Assert.Null(SectionCeilings.Read(new[] { P(0, 0), P(1000, 0), P(1000, 30), P(0, 10) }));   // dày hai đầu khác nhau
            List<Vector2> outline = SectionCeilings.Outline(Step(), T);
            outline.Insert(1, P(300, -40));
            Assert.Null(SectionCeilings.Read(outline));
        }

        /// <summary>Kéo cạnh nào thì đổi đúng số của cạnh đó; phần còn lại đi theo để tấm vẫn dày đều.</summary>
        [Theory]
        [InlineData(600, 0, 600, 70, 100, 0, "700^0~250/60 1465^100~150/60 600^0")]        // mép + mặt ngoài gờ → rìa rộng thêm, tấm đứng đứng yên nên máng rộng theo
        [InlineData(460, 10, 460, 100, 60, 0, "600^0~90/60 1565^100~150/60 600^0")]        // tấm đứng dời vào → máng hẹp lại
        [InlineData(590, 70, 600, 70, 0, -20, "600^0~150/40 1565^100~150/60 600^0")]       // đầu gờ hạ xuống
        [InlineData(460, 100, 2305, 100, 0, 50, "600^0~150/60 1565^150~150/60 600^0")]     // mặt dưới tấm cao nâng lên
        [InlineData(0, 0, 0, 10, -200, 0, "800^0~150/60 1565^100~150/60 600^0")]           // đầu trái kéo ra
        [InlineData(2765, 0, 2765, 10, 135, 0, "600^0~150/60 1565^100~150/60 735^0")]      // đầu phải kéo ra
        public void Dragging_AnEdge_ChangesThatNumber(double ax, double ay, double bx, double by, double dx, double dy, string expected)
        {
            List<Vector2> was = SectionCeilings.Outline(Step(), T);
            foreach (Func<Vector2, Vector2> place in Moves(scaled: false))
            {
                List<Vector2> now = was.Select(p => place(Near(p, ax, ay) || Near(p, bx, by) ? p + P(dx, dy) : p)).ToList();
                List<Vector2>? next = SectionCeilings.Follow(was.Select(place).ToList(), now);
                Assert.NotNull(next);
                (List<SectionCeilingSpan> spans, double thickness) = SectionCeilings.Read(next!)!.Value;
                Assert.Equal(expected, Text(spans));
                Assert.Equal(T, thickness, 3);
                foreach (Vector2 p in was.Where(p => Near(p, ax, ay) || Near(p, bx, by)))
                {
                    Vector2 dropped = place(p + P(dx, dy));
                    Assert.Contains(next, q => q.DistanceTo(dropped) < 0.01); // đúng chỗ người dùng thả
                }
            }

            static bool Near(Vector2 p, double x, double y) => p.DistanceTo(P(x, y)) < 0.01;
        }

        [Fact]
        public void Stretching_PartOfTheCeiling_MovesWhatIsInTheWindow()
        {
            List<Vector2> was = SectionCeilings.Outline(Step(), T);
            // STRETCH quét nửa phải: mép phải, tấm đứng phải, đầu phải cùng dời 300.
            List<Vector2> now = was.Select(p => p.X > 1500 ? p + P(300, 0) : p).ToList();
            Assert.Equal("600^0~150/60 1865^100~150/60 600^0", Text(SectionCeilings.Read(SectionCeilings.Follow(was, now)!)!.Value.Spans));

            // Quét cả chỗ giật cấp bên trái dời sang phải 100: mép và tấm đứng cùng đi, máng không đổi.
            now = was.Select(p => p.X > 400 && p.X < 700 ? p + P(100, 0) : p).ToList();
            Assert.Equal("700^0~150/60 1465^100~150/60 600^0", Text(SectionCeilings.Read(SectionCeilings.Follow(was, now)!)!.Value.Spans));
        }

        [Fact]
        public void Dragging_IntoSomethingElse_KeepsTheUsersShape()
        {
            List<Vector2> was = SectionCeilings.Outline(Step(), T);
            Assert.Null(SectionCeilings.Follow(was, was.Select(p => p.X < 1 && p.Y < 1 ? p + P(-50, -200) : p.X < 1 ? p + P(30, 0) : p).ToList())); // hai đỉnh của đầu trái đi hai nơi
            Assert.Null(SectionCeilings.Follow(was, was.Skip(1).ToList()));                                                                       // xóa một đỉnh
            Assert.Null(SectionCeilings.Follow(was, was.Select(p => Math.Abs(p.X - 600) < 0.1 ? p + P(3000, 0) : p).ToList()));                   // mép kéo ra ngoài phòng
        }

        /// <summary>Kéo cả đầu trần lên hay xuống = trần dốc: giữ đúng hình đó; khung xương song song mặt trên, ty treo thẳng đứng tới đáy sàn.</summary>
        [Fact]
        public void RaisingOneEnd_MakesASlope_WithItsOwnFrameAndHangers()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2000d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2000, 500) };
            List<Vector2> flat = SectionCeilings.Outline(part.Ceiling, T);
            List<Vector2> sloped = flat.Select(p => p.X > 1000 ? p + P(0, 200) : p).ToList();
            Assert.Null(SectionCeilings.Follow(flat, sloped));
            Assert.True(SectionCeilings.IsFree(part, sloped));
            foreach (Func<Vector2, Vector2> place in Moves(scaled: false))
            {
                List<SectionBit> bits = SectionCeilings.Bits(part, sloped.Select(place).ToList());
                Assert.Equal(new[] { "frame", "hanger.1" }, bits.Select(b => b.Key));
                Assert.True(SectionShapes.Same(new[] { P(0, 40), P(2000, 240) }.Select(place).ToList(), bits[0].Points, 0.01));
                Assert.True(SectionShapes.Same(new[] { P(0, 40), P(2000, 240), P(2000, 500), P(0, 500) }.Select(place).ToList(), bits[1].Points, 0.01));
            }

            // Kéo ngang mà tay lệch lên xuống một chút thì vẫn là đổi rộng: cả tấm phẳng theo chỗ thả.
            Assert.Equal("2300^0", Text(SectionCeilings.Read(SectionCeilings.Follow(flat, flat.Select(p => p.X > 1000 ? p + P(300, 4) : p).ToList())!)!.Value.Spans));
            // Kéo một góc: cả tấm lên theo, vẫn dày đều.
            Assert.Equal("2000^0", Text(SectionCeilings.Read(SectionCeilings.Follow(flat, flat.Select((p, i) => i == 1 ? p + P(0, 50) : p).ToList())!)!.Value.Spans));
        }

        /// <summary>Dốc nhẹ trên tấm dày 10 chỉ làm đầu tấm lệch vài phần mười mm: vẫn phải là trần dốc, không phải trần phẳng bị xoay (người máy thử 25/12).</summary>
        [Theory]
        [InlineData(200)]
        [InlineData(100)]
        [InlineData(-60)]
        [InlineData(15)]
        public void GentleSlope_IsNotAFlatCeilingTurned(double rise)
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2765d }) };
            List<Vector2> flat = SectionCeilings.Outline(part.Ceiling!, T);
            foreach (bool right in new[] { true, false })
            {
                List<Vector2> sloped = flat.Select(p => p.X > 1000 == right ? p + P(0, rise) : p).ToList();
                double low = Math.Min(0, rise), left = right ? 0 : rise, far = right ? rise : 0;
                part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300 - low) };
                foreach (Func<Vector2, Vector2> place in Moves(scaled: false))
                {
                    List<Vector2> was = flat.Select(place).ToList(), now = sloped.Select(place).ToList();
                    Assert.Null(SectionCeilings.Follow(was, now));
                    Assert.True(SectionCeilings.IsFree(part, now));
                    Assert.Null(SectionShapes.Motion(was, now));
                    List<SectionBit> bits = SectionCeilings.Bits(part, now);
                    Assert.True(SectionShapes.Same(new[] { P(0, 40 + left), P(2765, 40 + far) }.Select(place).ToList(), bits[0].Points, 0.01));
                    Assert.True(SectionShapes.Same(new[] { P(0, 40 + left), P(2765, 40 + far), P(2765, 300), P(0, 300) }.Select(place).ToList(), bits[1].Points, 0.01)); // ty treo thẳng đứng tới đáy sàn
                }
            }
        }

        /// <summary>Xoay cả tấm một chút thì vẫn là trần phẳng, đủ số đo.</summary>
        [Fact]
        public void FlatCeilingTurnedALittle_StillReads()
        {
            double c = Math.Cos(0.036), s = Math.Sin(0.036);
            List<Vector2> flat = SectionCeilings.Outline(Of(new[] { 2765d }), T), turned = flat.Select(p => P((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c))).ToList();
            Assert.Equal("2765^0", Text(SectionCeilings.Read(turned)!.Value.Spans));
            Assert.NotNull(SectionShapes.Motion(flat, turned));
        }

        [Fact]
        public void SlopeRunningIntoTheSlab_StopsTheHangersThere()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2000d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 1800, 141) };
            List<Vector2> sloped = SectionCeilings.Outline(part.Ceiling, T).Select(p => p.X > 1000 ? p + P(0, 200) : p).ToList();
            SectionBit hanger = SectionCeilings.Bits(part, sloped).Single(b => b.Fill != null);
            Assert.Equal((0, 1000), (hanger.Points.Min(p => p.X), Math.Round(hanger.Points.Max(p => p.X), 6)));
            Assert.Equal(new[] { P(0, 40), P(1000, 140), P(1000, 141), P(0, 141) }, hanger.Points.Select(p => P(Math.Round(p.X, 6), Math.Round(p.Y, 6))));
        }

        /// <summary>Thêm đỉnh, kéo méo: hình của người dùng giữ nguyên, khung xương và ty treo theo mặt trên của hình đó — dời, xoay, lật cả trần cũng vậy.</summary>
        [Fact]
        public void FreeShapes_KeepTheirFrameAndHangers()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, T);
            List<SectionBit> before = SectionCeilings.Bits(part, outline);

            // Đỉnh thêm ở mặt dưới: mặt trên không đổi thì khung, ty treo không đổi.
            List<Vector2> under = outline.ToList();
            under.Insert(1, P(300, -40));
            part.Ceiling.Over[0].Level = 340; // cao 0 = chỗ thấp nhất, giờ thấp hơn 40
            Assert.Equal(before.Where(b => !b.Key.StartsWith("led")).Select(b => b.Key + Line(b.Points)), SectionCeilings.Bits(part, under).Select(b => b.Key + Line(b.Points)));

            // Mặt trên phần giữa có thêm một hộp cao 60: khung vòng lên, ty treo ngắn lại ở đó.
            part.Ceiling.Over[0].Level = 300;
            List<Vector2> box = outline.ToList();
            int at = box.FindIndex(p => p.DistanceTo(P(2315, 110)) < 0.01) + 1;
            box.InsertRange(at, new[] { P(1500, 110), P(1500, 170), P(1200, 170), P(1200, 110) });
            Assert.True(SectionCeilings.IsFree(part, box));
            foreach (Func<Vector2, Vector2> place in Moves(scaled: false))
            {
                List<SectionBit> bits = SectionCeilings.Bits(part, box.Select(place).ToList());
                Assert.Equal(new[] { "frame", "hanger.1", "hanger.2", "hanger.3", "hanger.4", "hanger.5" }, bits.Select(b => b.Key));
                Assert.True(SectionShapes.Same(
                    new[] { P(0, 40), P(420, 40), P(420, 140), P(1170, 140), P(1170, 200), P(1530, 200), P(1530, 140), P(2345, 140), P(2345, 40), P(2765, 40) }.Select(place).ToList(), bits[0].Points, 0.01));
                Assert.True(SectionShapes.SameCorners(SectionShapes.Rect(1170, 1530, 200, 300).Select(place).ToList(), bits[3].Points, 0.01));
            }

            static string Line(IEnumerable<Vector2> points) => string.Concat(points.Select(p => FormattableString.Invariant($" {p.X:0.##},{p.Y:0.##}")));
        }

        /// <summary>Uốn cong cả tấm (vòm lên, võng xuống, gần nửa vòng tròn): khung xương chạy theo đường cong, một mảng ty treo từ khung tới đáy sàn; xoay, lật cũng vậy.</summary>
        [Theory]
        [InlineData(200)]
        [InlineData(-150)]
        [InlineData(900)]
        public void CurvedCeiling_BendsItsFrameAndHangers(double rise)
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2000d }) };
            List<BulgePoint> loop = Vault(rise);
            double low = SectionCeilings.Flat(loop).Min(p => p.Y), radius = ((1000 * 1000) + (rise * rise)) / (2 * Math.Abs(rise));
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2000, 1200 - low) };
            foreach (Func<Vector2, Vector2> place in Moves(scaled: false))
            {
                List<BulgePoint> now = Put(loop, place);
                Assert.True(SectionCeilings.IsFree(part, now));
                List<SectionBit> bits = SectionCeilings.Bits(part, now);
                Assert.Equal(new[] { "frame", "hanger.1" }, bits.Select(b => b.Key));

                List<Vector2> frame = bits[0].Points, ring = bits[1].Points;
                Vector2 center = place(P(1000, 40 + rise - (Math.Sign(rise) * radius)));
                Assert.InRange(frame.Count, 10, 100);
                Assert.All(frame, p => Assert.InRange(p.DistanceTo(center), radius - 0.3, radius + 0.1));
                Assert.True(SectionShapes.Same(new[] { P(0, 40), P(2000, 40) }.Select(place).ToList(), new[] { frame[0], frame[frame.Count - 1] }, 0.01));
                Assert.True(SectionShapes.Same(frame.Concat(new[] { P(2000, 1200), P(0, 1200) }.Select(place)).ToList(), ring, 0.01));
            }
        }

        /// <summary>Đỉnh vòm chui vào sàn: ty treo dừng ở chỗ chạm, còn hai mảng hai bên.</summary>
        [Fact]
        public void VaultReachingTheSlab_KeepsHangersOnBothSides()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2000d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2000, 151) };
            List<List<Vector2>> areas = SectionCeilings.Bits(part, Vault(200)).Where(b => b.Fill != null).Select(b => b.Points).ToList();
            Assert.Equal(2, areas.Count);
            double left = areas[0].Max(p => p.X), right = areas[1].Min(p => p.X);
            Assert.InRange(left, 300, 400);
            Assert.Equal(2000 - left, right, 0);
            Assert.All(areas, a => Assert.Equal(150, a.Take(a.Count - 2).Max(p => p.Y), 6));
        }

        /// <summary>Giật cấp có phần giữa uốn vòm: khung vẫn vòng ra sau tấm đứng đúng chỗ cũ, ba mảng ty treo giữ tên; dây LED bên vẽ giữ.</summary>
        [Fact]
        public void StepWithACurvedMiddle_KeepsTheSameTurns()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 600) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, T);
            List<BulgePoint> loop = outline.Select(p => new BulgePoint(p, p.DistanceTo(P(2315, 110)) < 0.01 ? 0.15 : 0)).ToList();
            List<SectionBit> bits = SectionCeilings.Bits(part, loop);
            Assert.Equal(new[] { "frame", "hanger.1", "hanger.2", "hanger.3" }, bits.Select(b => b.Key));
            Assert.Equal(new[] { 420.0, 420, 2345, 2345 }, bits[0].Points.Select(p => Math.Round(p.X, 3)).Where(x => x == 420 || x == 2345));
            Assert.Equal((420, 2345), (bits[2].Points.Min(p => p.X), bits[2].Points.Max(p => p.X)));
            Assert.Equal(140 + (0.15 * (2315 - 450) / 2), bits[0].Points.Max(p => p.Y), 0);
            Assert.True(bits[0].Points.Zip(bits[0].Points.Skip(1), (a, b) => b.X - a.X).All(d => d >= -1e-6)); // không đi ngược
        }

        /// <summary>Thêm đỉnh làm trần gãy ở giữa: vẫn một mảng ty treo cho cả dải, nên mảng người dùng đã xóa ở chỗ khác không bị nhầm số.</summary>
        [Fact]
        public void BrokenCeiling_StillHasOneHangerAreaPerStrip()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2000d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2000, 500) };
            List<SectionBit> bits = SectionCeilings.Bits(part, new[] { P(0, 0), P(1000, 150), P(2000, 0), P(2000, 10), P(1000, 160), P(0, 10) });
            Assert.Equal(new[] { "frame", "hanger.1" }, bits.Select(b => b.Key));
            Assert.True(SectionShapes.Same(new[] { P(0, 40), P(1000, 190), P(2000, 40) }, bits[0].Points, 0.01));
            Assert.True(SectionShapes.Same(new[] { P(0, 40), P(1000, 190), P(2000, 40), P(2000, 500), P(0, 500) }, bits[1].Points, 0.01));
        }

        /// <summary>Trần phẳng rộng 2000, hai mặt cùng cong: giữa cao hơn hai đầu <paramref name="rise"/>.</summary>
        internal static List<BulgePoint> Vault(double rise) => new List<BulgePoint>
        {
            new BulgePoint(P(0, 0), -rise / 1000), new BulgePoint(P(2000, 0), 0), new BulgePoint(P(2000, T), rise / 1000), new BulgePoint(P(0, T), 0),
        };

        /// <summary>Nét bao có cung ở một thế khác: lật thì cung đổi chiều.</summary>
        internal static List<BulgePoint> Put(IEnumerable<BulgePoint> loop, Func<Vector2, Vector2> place)
        {
            int turn = Math.Sign((place(P(1, 0)) - place(P(0, 0))).Cross(place(P(0, 1)) - place(P(0, 0))));
            return loop.Select(p => new BulgePoint(place(p.Point), p.Bulge * turn)).ToList();
        }

        /// <summary>Khung xương của mọi hình trần đúng quy ước đang dùng ở hình triển khai phòng.</summary>
        [Theory]
        [MemberData(nameof(Every))]
        public void Frame_IsTheSameRuleAsTheRoomSheets(string text, SectionCeiling ceiling)
        {
            var boards = new List<(double X0, double X1, double Y)>();
            double edge = 0, back = 0;
            for (int j = 0; j < ceiling.Spans.Count; j++)
            {
                SectionCeilingSpan span = ceiling.Spans[j];
                edge += span.Width;
                double plate = j == ceiling.Spans.Count - 1 ? edge : edge + ((ceiling.Spans[j + 1].Raise > span.Raise ? -1 : 1) * (span.Cove > 0 ? span.Cove : T));
                boards.Add((back, plate, span.Raise));
                back = plate;
            }

            IEnumerable<Vector2> expected = RoomDeployRules.CeilingFrameSegments(boards, T + 30, 30).SelectMany(f => new[] { P(f.X0, f.Y), P(f.X1, f.Y) });
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = ceiling };
            Assert.True(SectionShapes.Same(expected.ToList(), SectionCeilings.Bits(part, SectionCeilings.Outline(ceiling, T))[0].Points, 0.001), text);
        }

        [Fact]
        public void Bits_AreTheFrame_TheLeds_AndHangersUpToTheSlab()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, T).Select(p => p + P(1120, 3200)).ToList();
            List<SectionBit> bits = SectionCeilings.Bits(part, outline);
            Assert.Equal(new[] { "frame", "led.1", "led.2", "hanger.1", "hanger.2", "hanger.3" }, bits.Select(b => b.Key));

            SectionBit frame = bits[0];
            Assert.False(frame.Closed);
            Assert.Equal(new[] { P(1120, 3240), P(1540, 3240), P(1540, 3340), P(3465, 3340), P(3465, 3240), P(3885, 3240) }, frame.Points); // trên tấm 30, đi sau tấm đứng 30

            SectionBit led = bits[1];
            Assert.Equal(1120 + 600 - 10 - 5 - 20, led.Points.Min(p => p.X), 6); // sát gờ, hở 5
            Assert.Equal(3210, led.Points.Min(p => p.Y), 6);
            Assert.Equal(20, led.Points.Max(p => p.X) - led.Points.Min(p => p.X), 6);
            Assert.Equal(DeployLayers.Elec, led.Role);

            SectionBit hanger = bits[4];
            Assert.Equal("ANSI31", hanger.Fill!.Pattern);
            Assert.Equal((1540, 3465, 3340, 3500), (hanger.Points.Min(p => p.X), hanger.Points.Max(p => p.X), hanger.Points.Min(p => p.Y), hanger.Points.Max(p => p.Y)));
        }

        [Fact]
        public void Bits_FollowAMirroredCeiling_AndSkipBeams()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 200d, 150 }, new[] { 2565d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 1000, 300), new SectionCeilingOver(1200, 2765, 300) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, T).Select(p => P(5000 - p.X, 3200 + p.Y)).ToList();
            List<SectionBit> hangers = SectionCeilings.Bits(part, outline).Where(b => b.Fill != null).ToList();
            Assert.All(hangers, h => Assert.Equal(3500, h.Points.Max(p => p.Y), 6));
            Assert.DoesNotContain(hangers, h => h.Points.Min(p => p.X) < 3900 && h.Points.Max(p => p.X) > 3850); // chừa chỗ dầm 1000–1200 (tính từ bên phải)
            Assert.Equal(2235, hangers.Min(h => h.Points.Min(p => p.X)), 6);
        }

        [Fact]
        public void NoSlabAbove_HasNoHangers_ButStillAFrame()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 3000d }) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling!, T);
            Assert.Equal(new[] { "frame" }, SectionCeilings.Bits(part, outline).Select(b => b.Key));
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 3000, 35) };
            Assert.Empty(SectionCeilings.Bits(part, outline)); // sàn sát ngay trên tấm: không còn chỗ cho khung
        }

        [Fact]
        public void MissingBits_StayOff_UntilTheGroupIsTurnedOnAgain()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, T);
            SectionBits.MarkMissing(part, outline.Select(p => new BulgePoint(p, 0)).ToList(), new[] { "frame", "led.1", "led.2", "hanger.1", "hanger.3" });
            Assert.True(SectionBits.IsOff(part, "hanger.2"));
            Assert.False(SectionBits.IsOff(part, "hanger.1"));

            SectionBits.SetOff(part, SectionCeilings.Hanger, true);
            Assert.All(new[] { "hanger.1", "hanger.2", "hanger.12" }, k => Assert.True(SectionBits.IsOff(part, k)));
            SectionBits.SetOff(part, SectionCeilings.Hanger, false);
            Assert.All(new[] { "hanger.1", "hanger.2" }, k => Assert.False(SectionBits.IsOff(part, k)));
            Assert.Null(part.Ceiling.Off);
            Assert.True(SectionBits.IsBit("hanger.2") && SectionBits.IsBit("led.1") && SectionBits.IsBit("frame") && SectionBits.IsBit("body") && !SectionBits.IsBit("left"));
        }

        [Fact]
        public void Scaling_KeepsEverythingInProportion()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = 9, Height = 3200, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300) };
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling, 9), twice = outline.Select(p => p * 2).ToList();
            List<SectionBit> bits = SectionCeilings.Bits(part, outline);
            SectionBits.Rescale(part, 2);
            Assert.Equal(18, part.Width);
            Assert.Equal(6400, part.Height);
            Assert.Equal("1200^0~300/120 3130^200~300/120 1200^0", Text(SectionCeilings.Read(twice, part.Ceiling.Zoom)!.Value.Spans)); // gờ dày 10 → 20 dù tấm chỉ dày 18
            List<SectionBit> after = SectionCeilings.Bits(part, twice);
            Assert.Equal(bits.Count, after.Count);
            for (int i = 0; i < bits.Count; i++)
            {
                Assert.All(bits[i].Points.Zip(after[i].Points, (a, b) => (a * 2).DistanceTo(b)), d => Assert.True(d < 0.01));
            }
        }

        [Fact]
        public void Data_SurvivesTheDrawingFile_AndOldPartsStayAsTheyWere()
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Height = 3200, TypeId = SectionCeilingKinds.Step, Ceiling = Step() };
            part.Ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2765, 300) };
            part.Ceiling.SetOff("frame", true);
            SectionPart copy = part.Clone();
            Assert.Equal(Text(part.Ceiling.Spans), Text(copy.Ceiling!.Spans));
            Assert.Equal(300, Assert.Single(copy.Ceiling.Over!).Level);
            Assert.True(copy.Ceiling.IsOff("frame"));
            Assert.Equal("Trần", SectionPartNames.Of(copy));

            SectionPart wall = JsonCodec.Deserialize<SectionPart>(JsonCodec.Serialize(new SectionPart()));
            Assert.Null(wall.Ceiling);
            Assert.DoesNotContain("ceiling", JsonCodec.Serialize(wall));
            Assert.Single(JsonCodec.Deserialize<SectionPart>("{\"kind\":\"ceiling\"}").Ceiling!.Spans); // dữ liệu thiếu vẫn mở được
        }

        private static IEnumerable<Func<Vector2, Vector2>> Moves(bool scaled = true)
        {
            yield return p => p;
            yield return p => p + P(12000, 3200);
            yield return p => P(-p.X, p.Y) + P(9000, 3200);                                     // MIRROR trái phải
            yield return p => P(p.X, -p.Y);                                                     // MIRROR trên dưới
            yield return p => P(-p.Y, p.X);                                                     // ROTATE 90
            double c = Math.Cos(0.3), s = Math.Sin(0.3);
            yield return p => P((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c)) + P(500, -700);
        }

        internal static bool CrossesItself(IReadOnlyList<Vector2> ring)
        {
            List<Segment2> sides = Polyline2.Segments(ring, true);
            for (int i = 0; i < sides.Count; i++)
            {
                for (int j = i + 2; j < sides.Count; j++)
                {
                    if ((i == 0 && j == sides.Count - 1) || !Touch(sides[i], sides[j]))
                    {
                        continue;
                    }

                    return true;
                }
            }

            return false;

            static bool Touch(Segment2 a, Segment2 b)
            {
                double x0 = Math.Max(Math.Min(a.Start.X, a.End.X), Math.Min(b.Start.X, b.End.X)), x1 = Math.Min(Math.Max(a.Start.X, a.End.X), Math.Max(b.Start.X, b.End.X));
                double y0 = Math.Max(Math.Min(a.Start.Y, a.End.Y), Math.Min(b.Start.Y, b.End.Y)), y1 = Math.Min(Math.Max(a.Start.Y, a.End.Y), Math.Max(b.Start.Y, b.End.Y));
                return x1 - x0 >= -0.01 && y1 - y0 >= -0.01; // mọi cạnh song song hai trục
            }
        }
    }
}
