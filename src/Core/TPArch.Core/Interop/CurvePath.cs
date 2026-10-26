using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Đường nét CAD thường (line / polyline thẳng) chở trong vân tay "hiện trạng" của đối tượng đối tác vẽ thêm (ADR-0011 I8b — nhận nuôi): bộ quét
    /// đọc file đối tác, bộ áp (không mở được file đó) dựng tường từ đường này. Ghi vào <see cref="BimFingerprint.Attributes"/>.
    /// </summary>
    public static class CurvePath
    {
        public const string PathKey = "DUONG";

        public const string ClosedKey = "KIN";

        /// <summary>Ghi đường (toạ độ làm tròn 0,01 mm) vào <paramref name="fingerprint"/>; điểm đầu = X / Y.</summary>
        public static void Write(BimFingerprint fingerprint, IReadOnlyList<Vector2> points, bool closed)
        {
            if (fingerprint is null)
            {
                throw new ArgumentNullException(nameof(fingerprint));
            }

            List<Vector2> list = (points ?? Array.Empty<Vector2>()).ToList();
            fingerprint.Attributes[PathKey] = string.Join(";", list.Select(p => Number(p.X) + "," + Number(p.Y)));
            fingerprint.Attributes[ClosedKey] = closed ? "1" : "0";
            if (list.Count > 0)
            {
                fingerprint.X = list[0].X;
                fingerprint.Y = list[0].Y;
            }
        }

        /// <summary>Đọc đường; không có / hỏng → false.</summary>
        public static bool TryRead(BimFingerprint? fingerprint, out List<Vector2> points, out bool closed)
        {
            points = new List<Vector2>();
            closed = false;
            if (fingerprint is null || !fingerprint.Attributes.TryGetValue(PathKey, out string? text) || string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            foreach (string pair in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] xy = pair.Split(',');
                if (xy.Length != 2
                    || !double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                    || !double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                {
                    points.Clear();
                    return false;
                }

                points.Add(new Vector2(x, y));
            }

            closed = fingerprint.Attributes.TryGetValue(ClosedKey, out string? flag) && flag == "1";
            return points.Count >= 2;
        }

        /// <summary>Hai đường trùng nhau (cùng điểm theo thứ tự, sai số <see cref="Tolerance.Length"/>).</summary>
        public static bool Same(BimFingerprint? a, BimFingerprint? b)
        {
            if (!TryRead(a, out List<Vector2> pa, out bool ca) || !TryRead(b, out List<Vector2> pb, out bool cb) || ca != cb || pa.Count != pb.Count)
            {
                return false;
            }

            return pa.Zip(pb, (p, q) => p.DistanceTo(q)).All(d => d <= Tolerance.Length);
        }

        private static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
    }
}
