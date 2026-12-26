using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Kiểu đầu của chỉ nhiều điểm trên mặt cắt (phím C khi vẽ xoay vòng cắt → thấy → cụt).</summary>
    public static class MoldingEnds
    {
        /// <summary>Biên dạng CẮT (polyline kín, nét cắt) — đầu chỉ chạm tường bị cắt.</summary>
        public const int Cut = 0;

        /// <summary>Biên dạng THẤY (viền ngoài, nét thấy) — chỉ quay góc ra sau.</summary>
        public const int Seen = 1;

        /// <summary>Đầu CỤT: một nét đứng từ trần xuống đáy chỉ.</summary>
        public const int Open = 2;

        public static int Next(int end) => (Normalize(end) + 1) % 3;

        public static int Normalize(int end) => end < Cut || end > Open ? Cut : end;

        public static string Label(int end) => Normalize(end) switch
        {
            Seen => "Thấy",
            Open => "Cụt",
            _ => "Cắt",
        };
    }

    /// <summary>
    /// CHỈ NHIỀU ĐIỂM trên mặt cắt / mặt đứng (người dùng chốt 21/12, spec interior/ceiling-molding.md "Chỉ nhiều điểm"): bấm góc trần → các góc gấp của tường → điểm cuối, mọi điểm
    /// CÙNG một cao độ (trần giật cấp = vẽ đoạn khác). Toạ độ bản vẽ (WCS): gốc = điểm trần đầu tiên, các trạm theo trục X; người dùng xoay hoặc lật ngược hình (26/12) → trục đó nghiêng
    /// góc <see cref="Turn"/>.
    /// </summary>
    [DataContract]
    public sealed class MoldingRun
    {
        public MoldingRun()
        {
            SetDefaults();
        }

        /// <summary>X điểm trần đầu tiên (mm, toạ độ bản vẽ).</summary>
        [DataMember(Name = "x", Order = 1)]
        public double OriginX { get; set; }

        /// <summary>Y mặt trần (mm, toạ độ bản vẽ) — mọi điểm cùng cao độ này.</summary>
        [DataMember(Name = "y", Order = 2)]
        public double OriginY { get; set; }

        /// <summary>Trạm theo X tính từ <see cref="OriginX"/> theo thứ tự bấm: đầu = 0, giữa = góc gấp, cuối = đầu kia (một chiều, tăng hoặc giảm).</summary>
        [DataMember(Name = "stations", Order = 3)]
        public List<double> Stations { get; set; } = null!;

        /// <summary>Mỗi góc gấp (trạm giữa): biên dạng thấy quay về −1 = đoạn TRƯỚC, +1 = đoạn SAU (theo chiều bấm). Thiếu → <see cref="MoldingRunRules.DefaultFace"/>.</summary>
        [DataMember(Name = "faces", Order = 4)]
        public List<int> Faces { get; set; } = null!;

        /// <summary>Đầu ở điểm bấm đầu tiên — <see cref="MoldingEnds"/>.</summary>
        [DataMember(Name = "endA", Order = 5, EmitDefaultValue = false)]
        public int EndA { get; set; }

        /// <summary>Đầu ở điểm bấm cuối — <see cref="MoldingEnds"/>.</summary>
        [DataMember(Name = "endB", Order = 6, EmitDefaultValue = false)]
        public int EndB { get; set; }

        /// <summary>Góc nghiêng của trục trạm quanh điểm trần đầu tiên (radian, ngược chiều kim đồng hồ): chỉ chạy theo trần dốc, hình cắt bị xoay. 0 = nằm ngang, như lúc vẽ.</summary>
        [DataMember(Name = "turn", Order = 7, EmitDefaultValue = false)]
        public double Turn { get; set; }

        /// <summary>Hướng chạy theo trục trạm (+1 / −1).</summary>
        public int Direction => Stations.Count > 0 && Stations[Stations.Count - 1] < 0 ? -1 : 1;

        /// <summary>Trên bản vẽ chỉ chạy từ phải sang trái (đầu A ở bên phải).</summary>
        public bool RunsLeft => Direction * (Math.Abs(Math.Cos(Turn)) < 1e-6 ? 1 : Math.Cos(Turn)) < 0;

        public double StartX => ToDrawing(new Vector2(Stations.Count > 0 ? Stations[0] : 0, 0)).X;

        public double EndX => ToDrawing(new Vector2(Stations.Count > 0 ? Stations[Stations.Count - 1] : 0, 0)).X;

        /// <summary>Toạ độ của chỉ (X = trạm, Y = cao so với mặt trần / sàn) → toạ độ bản vẽ.</summary>
        public Vector2 ToDrawing(Vector2 point) => new Vector2(OriginX, OriginY) + Turned(point, Turn);

        /// <summary>Ngược của <see cref="ToDrawing"/>.</summary>
        public Vector2 FromDrawing(Vector2 point) => Turned(point - new Vector2(OriginX, OriginY), -Turn);

        internal static Vector2 Turned(Vector2 v, double angle)
        {
            if (angle == 0)
            {
                return v; // nằm ngang: đúng từng số như trước, không lẫn sai số cos / sin
            }

            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            return new Vector2((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos));
        }

        /// <summary>Mặt của góc gấp thứ <paramref name="fold"/> (1 = trạm giữa đầu tiên).</summary>
        public int FaceAt(int fold) =>
            fold - 1 >= 0 && fold - 1 < Faces.Count && Faces[fold - 1] != 0 ? Math.Sign(Faces[fold - 1]) : MoldingRunRules.DefaultFace(fold);

        public MoldingRun Clone() => new MoldingRun
        {
            OriginX = OriginX,
            OriginY = OriginY,
            Stations = Stations.ToList(),
            Faces = Faces.ToList(),
            EndA = EndA,
            EndB = EndB,
            Turn = Turn,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Stations = new List<double>();
            Faces = new List<int>();
        }
    }

    /// <summary>Nét của chỉ nhiều điểm: biên dạng cắt (kín), nét thấy (hở), nét đáy chỉ = polyline mang dữ liệu.</summary>
    public sealed class MoldingRunShape
    {
        /// <summary>Mọi nét trừ nét đáy, theo thứ tự ghi lên bản vẽ: biên dạng cắt trước, nét thấy sau.</summary>
        public List<MoldingLine> Lines { get; } = new List<MoldingLine>();

        public IReadOnlyList<List<Vector2>> Cut => Lines.Where(l => l.Closed).Select(l => l.Points.ToList()).ToList();

        public IReadOnlyList<List<Vector2>> Seen => Lines.Where(l => !l.Closed).Select(l => l.Points.ToList()).ToList();

        /// <summary>Nét thấy đáy chỉ (từ phía đầu A sang đầu B) — chính polyline mang dữ liệu.</summary>
        public Vector2 BottomA { get; set; }

        public Vector2 BottomB { get; set; }
    }

    /// <summary>
    /// Vùng chỉ nhiều điểm che (nét thấy đứng nằm trong bị cắt ở mép chỉ — "phào che nét thấy cạnh tường", người dùng 21/12). Chỉ trần: mép = đáy chỉ, mặt tì = trần; len: mép = đỉnh
    /// len, mặt tì = sàn (nét thấy từ trên xuống bị cắt ở đỉnh len).
    /// </summary>
    public readonly struct MoldingCover
    {
        /// <param name="frame">Chỉ bị xoay nghiêng: các số kia theo toạ độ của chính nó (<see cref="MoldingRun.FromDrawing"/>); null = toạ độ bản vẽ.</param>
        public MoldingCover(double x0, double x1, double edge, double slab, MoldingRun? frame = null)
        {
            X0 = Math.Min(x0, x1);
            X1 = Math.Max(x0, x1);
            Edge = edge;
            Slab = slab;
            Frame = frame;
        }

        public MoldingRun? Frame { get; }

        public double X0 { get; }

        public double X1 { get; }

        /// <summary>Y mép xa mặt tì (chỉ trần: đáy chỉ = trần − cao; len: đỉnh len = sàn + cao).</summary>
        public double Edge { get; }

        /// <summary>Y mặt tì (trần / sàn).</summary>
        public double Slab { get; }

        /// <summary>Hướng Y từ mặt tì ra mép: −1 chỉ trần, +1 len.</summary>
        public int Away => Edge > Slab ? 1 : -1;

        /// <summary>Độ xa mặt tì của <paramref name="y"/> (dương = về phía mép chỉ).</summary>
        public double Depth(double y) => (y - Slab) * Away;
    }

    /// <summary>Luật hình học chỉ nhiều điểm trên mặt cắt (Core, có test) — giống demo người dùng duyệt 21/12.</summary>
    public static class MoldingRunRules
    {
        /// <summary>Hai trạm gần hơn chừng này (mm) coi là một.</summary>
        public const double MinStep = 1;

        /// <summary>Nét thấy nằm trong dải chỉ (không tính sát hai đầu chừng này mm) bị che.</summary>
        private const double CoverInset = 0.5;

        /// <summary>Đầu nét thấy cao hơn mặt trần quá chừng này thì không phải nét cạnh tường dưới trần → không cắt.</summary>
        private const double CoverSlack = 1;

        /// <summary>Mặc định "trụ lồi": góc gấp lẻ quay về đoạn trước, góc chẵn về đoạn sau.</summary>
        public static int DefaultFace(int fold) => fold % 2 == 1 ? -1 : 1;

        /// <summary>Chỉ nhiều điểm hợp lệ: ≥ 2 trạm, đầu = 0, cùng một chiều, mỗi bước ≥ <see cref="MinStep"/>.</summary>
        public static bool IsValid(MoldingRun? run)
        {
            if (run is null || run.Stations.Count < 2 || Math.Abs(run.Stations[0]) > 1e-9)
            {
                return false;
            }

            int dir = run.Direction;
            for (int i = 1; i < run.Stations.Count; i++)
            {
                if ((run.Stations[i] - run.Stations[i - 1]) * dir < MinStep)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Dựng chỉ từ các điểm bấm (toạ độ bản vẽ): giữ cao độ điểm đầu, bỏ điểm trùng / quay ngược chiều. null = chưa đủ hai điểm khác nhau (một điểm = biên dạng cắt đơn như cũ).
        /// </summary>
        public static MoldingRun? FromClicks(IReadOnlyList<Vector2> clicks, IReadOnlyList<int>? faces, int endA, int endB)
        {
            if (clicks is null || clicks.Count < 2)
            {
                return null;
            }

            var run = new MoldingRun { OriginX = clicks[0].X, OriginY = clicks[0].Y, EndA = MoldingEnds.Normalize(endA), EndB = MoldingEnds.Normalize(endB) };
            run.Stations.Add(0);
            int dir = 0;
            var kept = new List<int> { 0 };
            for (int i = 1; i < clicks.Count; i++)
            {
                double s = clicks[i].X - clicks[0].X;
                double step = s - run.Stations[run.Stations.Count - 1];
                if (Math.Abs(step) < MinStep)
                {
                    continue;
                }

                int sign = Math.Sign(step);
                if (dir == 0)
                {
                    dir = sign;
                }
                else if (sign != dir)
                {
                    continue; // quay ngược chiều: bỏ điểm (một chỉ đi một chiều)
                }

                run.Stations.Add(s);
                kept.Add(i);
            }

            if (run.Stations.Count < 2)
            {
                return null;
            }

            for (int k = 1; k < kept.Count - 1; k++)
            {
                int click = kept[k];
                int face = faces != null && click - 1 >= 0 && click - 1 < faces.Count && faces[click - 1] != 0 ? Math.Sign(faces[click - 1]) : DefaultFace(k);
                run.Faces.Add(face);
            }

            return run;
        }

        /// <summary>Bề rộng biên dạng ở độ hạ <paramref name="depth"/> (mm dưới trần) — chỗ nét thấy ngang chạm biên dạng ở đầu chỉ.</summary>
        public static double ExtentAt(IReadOnlyList<Vector2> scaled, double depth)
        {
            double best = 0;
            if (scaled is null)
            {
                return best;
            }

            for (int i = 0; i < scaled.Count; i++)
            {
                Vector2 a = scaled[i], b = scaled[(i + 1) % scaled.Count];
                if (Math.Abs(a.Y - depth) < 1e-6)
                {
                    best = Math.Max(best, a.X);
                }

                if ((a.Y - depth) * (b.Y - depth) < 0)
                {
                    best = Math.Max(best, a.X + ((b.X - a.X) * (depth - a.Y) / (b.Y - a.Y)));
                }
            }

            return best;
        }

        /// <summary>Độ hạ các nét thấy ngang (mỗi bậc nằm ngang của biên dạng + đáy chỉ), tăng dần; cuối = đáy chỉ.</summary>
        public static List<double> Drops(CeilingMolding molding)
        {
            List<Vector2> swapped = MoldingRules.Scaled(molding).Select(p => new Vector2(p.Y, p.X)).ToList();
            return MoldingRules.Ribs(swapped, molding.Height, molding.OutlineOnly);
        }

        /// <summary>
        /// Nét chỉ nhiều điểm: nét đỉnh dán trần, hai đầu (cắt = biên dạng kín / thấy = viền ngoài biên dạng / cụt = nét đứng), nét thấy ngang mỗi bậc (dừng ở biên dạng đầu chỉ), mỗi góc gấp viền
        /// ngoài biên dạng quay theo <see cref="MoldingRun.FaceAt"/>. Nét đáy chỉ tách riêng (<see cref="MoldingRunShape.BottomA"/> → B). Dựng theo toạ độ của chỉ rồi đặt lên bản vẽ.
        /// </summary>
        public static MoldingRunShape Build(CeilingMolding molding)
        {
            var shape = new MoldingRunShape();
            MoldingRun? run = molding?.Run;
            if (molding is null || run is null || run.Stations.Count < 2)
            {
                return shape;
            }

            List<Vector2> scaled = MoldingRules.Scaled(molding);
            double h = molding.Height;
            int s = molding.Away; // chỉ trần đi xuống, len đi lên
            int dir = run.Direction;
            double xa = run.Stations[0], xb = run.Stations[run.Stations.Count - 1];
            var seen = new List<MoldingLine>();
            List<Vector2> Outline(double x, int toward) => scaled.Select(p => new Vector2(x + (toward * p.X), s * p.Y)).ToList();
            List<Vector2> Silhouette(double x, int toward) => scaled.Skip(1).Select(p => new Vector2(x + (toward * p.X), s * p.Y)).ToList();
            MoldingLine Line(string role, bool closed, IEnumerable<Vector2> points) => new MoldingLine(points.Select(run.ToDrawing).ToList(), closed, !closed, role);

            void End(double x, int type, int toward, bool first)
            {
                switch (MoldingEnds.Normalize(type))
                {
                    case MoldingEnds.Seen:
                        seen.Add(Line(MoldingRoles.SeenEnd(first), false, Silhouette(x, toward)));
                        break;
                    case MoldingEnds.Open:
                        seen.Add(Line(MoldingRoles.SeenEnd(first), false, new[] { new Vector2(x, 0), new Vector2(x, s * h) }));
                        break;
                    default:
                        shape.Lines.Add(Line(MoldingRoles.CutEnd(first), true, Outline(x, toward)));
                        break;
                }
            }

            End(xa, run.EndA, dir, true);
            End(xb, run.EndB, -dir, false);
            // Nét đỉnh (lưng chỉ dán trần) — chỉ vẽ ở chỗ trống vẫn đủ hình; trùng nét trần là hai đối tượng khác nhau (như biên dạng cắt dán trần).
            double top = ExtentAt(scaled, 0);
            double ta = xa + (MoldingEnds.Normalize(run.EndA) != MoldingEnds.Open ? dir * top : 0);
            double tb = xb - (MoldingEnds.Normalize(run.EndB) != MoldingEnds.Open ? dir * top : 0);
            if ((tb - ta) * dir > MinStep)
            {
                seen.Add(Line(MoldingRoles.Top, false, new[] { new Vector2(ta, 0), new Vector2(tb, 0) }));
            }

            List<double> drops = Drops(molding);
            for (int i = 0; i < drops.Count; i++)
            {
                double d = drops[i];
                double ext = ExtentAt(scaled, d);
                double a = xa + (MoldingEnds.Normalize(run.EndA) != MoldingEnds.Open ? dir * ext : 0);
                double b = xb - (MoldingEnds.Normalize(run.EndB) != MoldingEnds.Open ? dir * ext : 0);
                bool bottom = i == drops.Count - 1;
                if ((b - a) * dir <= MinStep)
                {
                    if (bottom)
                    {
                        a = xa;
                        b = xb; // chỉ quá ngắn: nét đáy vẫn có (polyline mang dữ liệu)
                    }
                    else
                    {
                        continue;
                    }
                }

                if (bottom)
                {
                    shape.BottomA = run.ToDrawing(new Vector2(a, s * d));
                    shape.BottomB = run.ToDrawing(new Vector2(b, s * d));
                }
                else
                {
                    seen.Add(Line(MoldingRoles.Step(i), false, new[] { new Vector2(a, s * d), new Vector2(b, s * d) }));
                }
            }

            for (int i = 1; i < run.Stations.Count - 1; i++)
            {
                seen.Add(Line(MoldingRoles.Fold(i), false, Silhouette(run.Stations[i], run.FaceAt(i) * dir)));
            }

            shape.Lines.AddRange(seen);
            return shape;
        }

        /// <summary>Cả hình được dời, xoay, lật, phóng đều: chỉ sau phép đó (cỡ biên dạng × <see cref="PlanarMap.Factor"/> do người gọi).</summary>
        public static MoldingRun Transform(MoldingRun run, PlanarMap map)
        {
            MoldingRun next = run.Clone();
            Vector2 origin = map.Apply(new Vector2(run.OriginX, run.OriginY));
            next.OriginX = origin.X;
            next.OriginY = origin.Y;
            next.Turn = Level(map.Angle(run.Turn) + (map.Mirrored ? Math.PI : 0)); // lật = chạy ngược chiều trạm trên trục đã xoay
            next.Stations = run.Stations.Select(s => s * (map.Mirrored ? -map.Factor : map.Factor)).ToList();
            return next;
        }

        /// <summary>Vẫn đúng chỉ đó, đọc từ đầu kia lại (người dùng đảo chiều nét đáy: REVERSE, PEDIT).</summary>
        public static MoldingRun Reverse(MoldingRun run)
        {
            MoldingRun next = run.Clone();
            double end = run.Stations[run.Stations.Count - 1];
            Vector2 origin = run.ToDrawing(new Vector2(end, 0));
            next.OriginX = origin.X;
            next.OriginY = origin.Y;
            next.Stations = Enumerable.Reverse(run.Stations).Select(s => s - end).ToList();
            next.Faces = Enumerable.Range(1, Math.Max(0, run.Stations.Count - 2)).Select(i => -run.FaceAt(i)).Reverse().ToList();
            next.EndA = run.EndB;
            next.EndB = run.EndA;
            return next;
        }

        /// <summary>
        /// Polyline mang dữ liệu (nét đáy) bị người dùng sửa: MOVE, ROTATE → cả chỉ theo; kéo một đầu → đầu đó dài / ngắn ra (kéo xiên thì chỉ nghiêng theo), góc gấp giữa đứng yên (góc tường
        /// không đổi chỗ), góc gấp nằm ngoài đầu mới thì mất. <paramref name="expectedA"/> / <paramref name="expectedB"/> = nét đáy theo dữ liệu, <paramref name="actualA"/> /
        /// <paramref name="actualB"/> = đang có trên bản vẽ.
        /// </summary>
        public static MoldingRun Resync(MoldingRun run, Vector2 expectedA, Vector2 expectedB, Vector2 actualA, Vector2 actualB) => Relay(run, expectedA, expectedB, actualA, actualB).Run;

        /// <summary>Như <see cref="Resync"/>; <c>Folds</c> = số thứ tự (từ 1) lúc trước của từng góc gấp còn lại.</summary>
        internal static (MoldingRun Run, List<int> Folds) Relay(MoldingRun run, Vector2 expectedA, Vector2 expectedB, Vector2 actualA, Vector2 actualB)
        {
            MoldingRun next = run.Clone();
            List<int> folds = Enumerable.Range(1, Math.Max(0, run.Stations.Count - 2)).ToList();
            double length = (expectedB - expectedA).Length, now = (actualB - actualA).Length;
            if (now < Tolerance.Length || length < Tolerance.Length || ((actualA - expectedA).Length < Tolerance.Length && (actualB - expectedB).Length < Tolerance.Length))
            {
                return (next, folds);
            }

            bool whole = Math.Abs(now - length) < 0.01;
            int dir = run.Direction;
            double turn = Level((actualB - actualA).Angle - (expectedB - expectedA).Angle);
            if (!whole && Math.Abs(turn) > Math.PI - 1e-3)
            {
                turn = Level(turn + Math.PI); // kéo một đầu vượt qua đầu kia: chỉ đổi chiều chạy, không lộn ngược
                dir = -dir;
            }

            // Chỗ của nét đáy so với hai trạm đầu, cuối (đầu cắt / thấy thì nét đáy lùi vào đúng bề rộng biên dạng ở đáy).
            Vector2 a = run.FromDrawing(expectedA), b = run.FromDrawing(expectedB);
            double insetA = (a.X - run.Stations[0]) * run.Direction, insetB = (run.Stations[run.Stations.Count - 1] - b.X) * run.Direction;
            next.Turn = Level(run.Turn + turn);
            Vector2 origin = actualA - MoldingRun.Turned(new Vector2(dir * insetA, a.Y), next.Turn);
            next.OriginX = origin.X;
            next.OriginY = origin.Y;
            if (whole)
            {
                return (next, folds); // dời, xoay nguyên chỉ
            }

            double end = next.FromDrawing(actualB).X + (dir * insetB);
            if (end * dir < MinStep)
            {
                end = dir * MinStep;
            }

            next.Stations = new List<double> { 0 };
            next.Faces = new List<int>();
            var kept = new List<int>();
            IEnumerable<int> order = dir == run.Direction ? folds : Enumerable.Reverse(folds);
            foreach (int fold in order)
            {
                double station = next.FromDrawing(run.ToDrawing(new Vector2(run.Stations[fold], 0))).X;
                if ((station - next.Stations[next.Stations.Count - 1]) * dir >= MinStep && (end - station) * dir >= MinStep)
                {
                    next.Stations.Add(station);
                    next.Faces.Add(run.FaceAt(fold) * run.Direction * dir);
                    kept.Add(fold);
                }
            }

            next.Stations.Add(end);
            return (next, kept);
        }

        /// <summary>Góc gọn trong (−π, π]; lệch ngang chưa tới một phần triệu radian = nằm ngang.</summary>
        internal static double Level(double angle)
        {
            double a = Angles.Near(angle, 0);
            a = a <= -Math.PI + 1e-9 ? Math.PI : a;
            return Math.Abs(a) < 1e-6 ? 0 : a;
        }

        /// <summary>Vùng che của chỉ nhiều điểm (giữa hai đầu, từ đáy chỉ lên trần).</summary>
        public static MoldingCover? Cover(CeilingMolding? molding)
        {
            if (molding?.Run is not MoldingRun run || !molding.IsRun || run.Stations.Count < 2)
            {
                return null;
            }

            double edge = molding.Away * molding.Height;
            return run.Turn == 0
                ? new MoldingCover(run.StartX, run.EndX, run.OriginY + edge, run.OriginY)
                : new MoldingCover(run.Stations[0], run.Stations[run.Stations.Count - 1], edge, 0, run);
        }

        /// <summary>Hai bản số liệu của một dải chỉ che đúng cùng một chỗ (đổi kiểu đầu, góc gấp, biên dạng cùng cỡ thì chỗ che không đổi).</summary>
        public static bool SameCover(CeilingMolding? a, CeilingMolding? b)
        {
            bool Near(double u, double v) => Math.Abs(u - v) <= 0.001;
            return Cover(a) is MoldingCover x && Cover(b) is MoldingCover y && Near(x.X0, y.X0) && Near(x.X1, y.X1) && Near(x.Edge, y.Edge) && Near(x.Slab, y.Slab)
                && (x.Frame is null ? y.Frame is null : y.Frame != null && Near(x.Frame.OriginX, y.Frame.OriginX) && Near(x.Frame.OriginY, y.Frame.OriginY)
                    && Math.Abs(x.Frame.Turn - y.Frame.Turn) <= 1e-9);
        }

        /// <summary>
        /// Đầu <paramref name="end"/> của nét thấy (đoạn tới <paramref name="other"/>) nằm SAU chỉ: trong dải (không tính sát hai đầu), từ đáy chỉ lên tới trần, đoạn đi xuống ra dưới
        /// đáy chỉ → điểm mới ở đáy chỉ. null = không bị che (nằm ngoài, nằm ngang, cả đoạn trong vùng che…).
        /// </summary>
        public static Vector2? TrimEnd(MoldingCover cover, Vector2 end, Vector2 other)
        {
            if (cover.Frame is MoldingRun frame)
            {
                return TrimEnd(new MoldingCover(cover.X0, cover.X1, cover.Edge, cover.Slab), frame.FromDrawing(end), frame.FromDrawing(other)) is Vector2 cut ? frame.ToDrawing(cut) : (Vector2?)null;
            }

            double h = cover.Depth(cover.Edge), de = cover.Depth(end.Y), dother = cover.Depth(other.Y);
            if (end.X <= cover.X0 + CoverInset || end.X >= cover.X1 - CoverInset || de >= h - Tolerance.Length || de < -CoverSlack || dother <= h + Tolerance.Length)
            {
                return null;
            }

            double t = (h - de) / (dother - de);
            Vector2 p = end + ((other - end) * t);
            return p.X > cover.X0 + CoverInset && p.X < cover.X1 - CoverInset ? new Vector2(p.X, cover.Edge) : (Vector2?)null;
        }
    }
}
