using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Figures
{
    /// <summary>Vai của một nét trong hình của bảng nhỏ (màu + độ đậm do giao diện đặt).</summary>
    public enum FigureTone
    {
        /// <summary>Phần xung quanh đã có: nét mờ, nền rất nhạt.</summary>
        Around,

        /// <summary>Đối tượng đang vẽ / sửa: nét đậm, nền nhạt, có hatch.</summary>
        Main,

        /// <summary>Lớp phụ của đối tượng (vữa, hoàn thiện): nét mảnh, nền nhạt.</summary>
        Layer,

        /// <summary>Chỗ có thể thêm (lớp đang bằng 0): nét đứt mờ.</summary>
        Ghost,

        /// <summary>Đường tim, trục: nét đứt.</summary>
        Axis,
    }

    /// <summary>Một nét / mảng của hình (đơn vị tùy hình, trục Y hướng lên).</summary>
    public sealed class FigureShape
    {
        public FigureShape(FigureTone tone, bool closed, IReadOnlyList<Vector2> points, string hatch = "")
        {
            Tone = tone;
            Closed = closed;
            Points = points ?? throw new ArgumentNullException(nameof(points));
            Hatch = hatch ?? string.Empty;
        }

        public FigureTone Tone { get; }

        public bool Closed { get; }

        public IReadOnlyList<Vector2> Points { get; }

        /// <summary>Tên mẫu hatch vẽ trong hình (rỗng = không).</summary>
        public string Hatch { get; }
    }

    /// <summary>
    /// Một con số NẰM NGAY TRÊN HÌNH (người dùng 24/12: nhìn vào là hiểu, ít chữ): gõ thẳng vào số trên dim. <see cref="A"/> – <see cref="B"/> = đoạn được đo, <see cref="Outward"/> = hướng đặt dim ra
    /// ngoài. Hướng trùng phương đoạn đo (bề dày rất mỏng — lớp vữa) → số đứng bên cạnh, có nét dẫn.
    /// </summary>
    public sealed class FigureNumber
    {
        /// <param name="value">null = chưa có số (tự tính) — ô trống hiện <paramref name="placeholder"/>.</param>
        /// <param name="offset">Khoảng từ đoạn đo tới đường dim (đơn vị hình).</param>
        public FigureNumber(string key, Vector2 a, Vector2 b, Vector2 outward, double offset, double? value, string tip = "", string placeholder = "", bool editable = true)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            A = a;
            B = b;
            Outward = outward;
            Offset = offset;
            Value = value;
            Tip = tip ?? string.Empty;
            Placeholder = placeholder ?? string.Empty;
            Editable = editable;
        }

        public string Key { get; }

        public Vector2 A { get; }

        public Vector2 B { get; }

        public Vector2 Outward { get; }

        public double Offset { get; }

        public double? Value { get; }

        public string Tip { get; }

        public string Placeholder { get; }

        public bool Editable { get; }

        /// <summary>Số đứng cạnh đoạn đo (nét dẫn) thay vì nằm trên đường dim song song.</summary>
        public bool IsBeside => A.DistanceTo(B) < 1e-9 || Math.Abs((B - A).Normalized().Dot(Outward)) > 0.7;

        /// <summary>Tâm ô số.</summary>
        public Vector2 Center => ((A + B) * 0.5) + (Outward * Offset);
    }

    /// <summary>Một chữ NẰM NGAY TRÊN HÌNH như trên bản vẽ (ký hiệu hai đầu đường cắt, tên vùng trích): bấm vào là gõ.</summary>
    public sealed class FigureLabel
    {
        public FigureLabel(string key, Vector2 at, string? text, string tip = "", bool editable = true, bool ringed = false)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            At = at;
            Text = text ?? string.Empty;
            Tip = tip ?? string.Empty;
            Editable = editable;
            Ringed = ringed;
        }

        public string Key { get; }

        /// <summary>Tâm chữ.</summary>
        public Vector2 At { get; }

        public string Text { get; }

        public string Tip { get; }

        public bool Editable { get; }

        /// <summary>Hình đã vẽ vòng quanh chữ (bóng tên trích đoạn): ô gõ không kẻ thêm khung.</summary>
        public bool Ringed { get; }
    }

    /// <summary>Hình minh hoạ + số của bảng nhỏ, vẽ bởi <c>TPArch.UI.Controls.DimFigure</c>. Thuần dữ liệu, mỗi loại đối tượng dựng ở lớp Core của nó (vd. <c>SectionFigures</c>).</summary>
    public sealed class Figure
    {
        public Figure(IEnumerable<FigureShape> shapes, IEnumerable<FigureNumber> numbers, IEnumerable<FigureLabel>? labels = null)
        {
            Shapes = shapes?.ToList() ?? throw new ArgumentNullException(nameof(shapes));
            Numbers = numbers?.ToList() ?? throw new ArgumentNullException(nameof(numbers));
            Labels = labels?.ToList() ?? new List<FigureLabel>();
        }

        public IReadOnlyList<FigureShape> Shapes { get; }

        public IReadOnlyList<FigureNumber> Numbers { get; }

        public IReadOnlyList<FigureLabel> Labels { get; }

        /// <summary>Cùng hình, số <paramref name="key"/> thành <paramref name="value"/>: hiện ngay số vừa gõ trong lúc bản vẽ còn đang vẽ lại.</summary>
        public Figure With(string key, double value) =>
            new Figure(Shapes, Numbers.Select(n => n.Key == key ? new FigureNumber(n.Key, n.A, n.B, n.Outward, n.Offset, value, n.Tip, n.Placeholder, n.Editable) : n), Labels);

        /// <summary>Cùng hình, chữ <paramref name="key"/> thành <paramref name="text"/>.</summary>
        public Figure With(string key, string text) =>
            new Figure(Shapes, Numbers, Labels.Select(l => l.Key == key ? new FigureLabel(l.Key, l.At, text, l.Tip, l.Editable, l.Ringed) : l));

        /// <summary>Khung bao mọi nét (chưa tính ô số, ô chữ).</summary>
        public (Vector2 Min, Vector2 Max) Bounds
        {
            get
            {
                List<Vector2> all = Shapes.SelectMany(s => s.Points).ToList();
                return all.Count == 0
                    ? (Vector2.Zero, Vector2.Zero)
                    : (new Vector2(all.Min(p => p.X), all.Min(p => p.Y)), new Vector2(all.Max(p => p.X), all.Max(p => p.Y)));
            }
        }
    }
}
