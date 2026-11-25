using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Tỷ lệ riêng của hình "phóng như trích đoạn" (R3b, spec room-deploy câu 23 — người dùng chốt 25/11): hình dựng ở tỷ lệ HÌNH (chữ / ký hiệu / dim theo tỷ lệ đó), rồi
    /// phóng nguyên hình × k = tỷ lệ khung ÷ tỷ lệ hình để in ở tỷ lệ khung ra đúng tỷ lệ hình. Số dim vẫn là số thật nhờ DIMLFAC = 1 / k (phía vẽ —
    /// <see cref="RoomViewDrawing.Magnify"/>). Thuần — test <c>RoomDeployLayoutTests</c>.
    /// </summary>
    public static class DeployMagnify
    {
        /// <summary>
        /// Phóng mọi thành phần của <paramref name="view"/> (toạ độ hình, gốc 0,0) × <paramref name="k"/>: nét, hatch, polyline (cả bề dày), dim, chữ, ghi chú, leader, ký hiệu (chỗ
        /// + Scale), block đồ (chỗ + Scale), viền / khung cắt, tên hình. Gốc mô hình (<see cref="RoomViewDrawing.ModelOrigin"/>) giữ nguyên — block nhóm chèn × k.
        /// </summary>
        public static RoomViewDrawing Apply(RoomViewDrawing view, double k)
        {
            if (view is null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            if (!(k > 0) || Math.Abs(k - 1) < 1e-9)
            {
                return view;
            }

            Vector2 P(Vector2 p) => p * k;
            Segment2 S(Segment2 s) => new Segment2(P(s.Start), P(s.End));

            List<DeployLine> lines = view.Lines.Select(l => l.With(S(l.Line))).ToList();
            view.Lines.Clear();
            view.Lines.AddRange(lines);

            List<DeployLeader> leaders = view.Leaders.Select(l => new DeployLeader(l.Points.Select(P), l.ArrowPaper, l.Source)).ToList();
            view.Leaders.Clear();
            view.Leaders.AddRange(leaders);

            List<DeployNote> notes = view.Notes.Select(n => new DeployNote(n.Id, n.Text, P(n.Anchor), P(n.TextAt), n.Left, n.Height * k, n.Source,
                n.Elbow.HasValue ? P(n.Elbow.Value) : (Vector2?)null) { Arrow = n.Arrow }).ToList();
            view.Notes.Clear();
            view.Notes.AddRange(notes);
            view.NoteLeftColumn *= k;
            view.NoteRightColumn *= k;
            view.NoteLeftOuter *= k;
            view.NoteRightOuter *= k;

            foreach (DeployHatch hatch in view.Hatches)
            {
                foreach (List<Vector2> loop in hatch.Loops)
                {
                    Scale(loop, k);
                }

                hatch.Scale *= k; // tỉ lệ dự phòng (vật liệu cũ) theo hình phóng; mật độ giấy (PaperSpacing) tự theo tỷ lệ khung
            }

            foreach (DeployPolyline polyline in view.Polylines)
            {
                Magnify(polyline, k);
            }

            foreach (List<Vector2> footprint in view.Footprints)
            {
                Scale(footprint, k);
            }

            List<(Vector2 Center, double Radius)> circles = view.Circles.Select(c => (P(c.Center), c.Radius * k)).ToList();
            view.Circles.Clear();
            view.Circles.AddRange(circles);

            List<DeployText> texts = view.Texts.Select(t => new DeployText(t.Text, P(t.At), t.Height * k, t.Rotation) { Source = t.Source, LeftAligned = t.LeftAligned }).ToList();
            view.Texts.Clear();
            view.Texts.AddRange(texts);

            foreach (DimLine dim in view.Dims)
            {
                dim.A = P(dim.A);
                dim.B = P(dim.B);
                dim.TextAt = P(dim.TextAt);
                dim.Foot = P(dim.Foot);
            }

            List<DeploySymbol> symbols = view.Symbols.Select(s => s.Placed(P(s.At), k)).ToList();
            view.Symbols.Clear();
            view.Symbols.AddRange(symbols);

            foreach (DeployBlock block in view.Blocks)
            {
                block.Position = P(block.Position);
                block.ScaleX *= k;
                block.ScaleY *= k;
            }

            foreach (int edge in view.EdgeSegments.Keys.ToList())
            {
                view.EdgeSegments[edge] = S(view.EdgeSegments[edge]);
            }

            if (view.Frame != null)
            {
                Magnify(view.Frame, k);
            }

            if (view.Clip != null)
            {
                Magnify(view.Clip, k);
            }

            if (view.TitleBlock is DeployTitle title)
            {
                title.Center = P(title.Center);
                title.Height *= k;
                title.ScaleCenter = P(title.ScaleCenter);
                title.ScaleHeight *= k;
            }

            view.BlockOrigin = P(view.BlockOrigin);
            view.BodyMin = P(view.BodyMin);
            view.BodyMax = P(view.BodyMax);
            view.Min = P(view.Min);
            view.Max = P(view.Max);
            view.Magnify *= k;
            return view;
        }

        private static void Magnify(DeployPolyline polyline, double k)
        {
            Scale(polyline.Points, k);
            polyline.Width *= k;
            if (polyline.Line is DeployLineStyle line && line.LinetypeScale > 0)
            {
                DeployLineStyle copy = line.Clone(); // tỉ lệ nét gõ tay của viền (dựng ở tỷ lệ hình) — phóng theo, nét đứt in ra đúng nhịp
                copy.LinetypeScale *= k;
                polyline.Line = copy;
            }
        }

        private static void Scale(List<Vector2> points, double k)
        {
            for (int i = 0; i < points.Count; i++)
            {
                points[i] = points[i] * k;
            }
        }
    }
}
