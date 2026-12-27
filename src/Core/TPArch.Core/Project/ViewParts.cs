using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một nét, chữ, ký hiệu con trong khối, nhìn theo ba mặt, mỗi mặt một mã băm: hình (loại + toạ độ), áo (layer, màu, kiểu nét, cỡ chữ), chữ.</summary>
    public sealed class PartLook
    {
        public PartLook(string shape, string dress, string text = "", (Vector2 Min, Vector2 Max)? box = null)
        {
            Shape = shape ?? string.Empty;
            Dress = dress ?? string.Empty;
            Text = text ?? string.Empty;
            Box = box;
        }

        public string Shape { get; }

        public string Dress { get; }

        public string Text { get; }

        /// <summary>Khung bao của nét thẳng, vùng tô (không ghi vào thẻ): nhận ra nét cũ và nét mới là một bức tường vừa dài ra. Null = loại không cần so.</summary>
        public (Vector2 Min, Vector2 Max)? Box { get; }

        public bool Same(PartLook other) => other != null && Shape == other.Shape && Dress == other.Dress && Text == other.Text;
    }

    /// <summary>Thẻ trên nét của tool: nó là nét nào của hình, lúc tool vẽ thì trông ra sao. Bây giờ trông khác = người dùng đã sửa trong khối (BEDIT, REFEDIT).</summary>
    public sealed class PartMark
    {
        /// <summary>Tên ứng dụng XData.</summary>
        public const string App = "TPA_KHUNG_NET";

        public PartMark(string key, PartLook written)
        {
            Key = key ?? string.Empty;
            Written = written ?? throw new ArgumentNullException(nameof(written));
        }

        public string Key { get; }

        public PartLook Written { get; }

        public override string ToString() => string.Join(" ", Key, Written.Shape, Written.Dress, Written.Text);

        public static PartMark? Parse(string? value)
        {
            string[] parts = (value ?? string.Empty).Split(' ');
            return parts.Length == 4 && parts[0].Length == ViewParts.KeyLength ? new PartMark(parts[0], new PartLook(parts[1], parts[2], parts[3])) : null;
        }
    }

    /// <summary>
    /// Sổ nét của một bản chèn: lần trước tool vẽ những nét nào, nét nào người dùng đã xóa trong khối (không vẽ lại nữa). Nằm trên bản chèn chứ không trên định nghĩa khối: COPY mang
    /// theo, đóng BEDIT không mất. Khóa dài bằng nhau, ghi liền thành một chuỗi.
    /// </summary>
    [DataContract]
    public sealed class PartBook
    {
        /// <summary>Số nét đã xóa nhớ nhiều nhất (cũ nhất quên trước).</summary>
        public const int MaxRemoved = 4000;

        public PartBook()
        {
            SetDefaults();
        }

        public PartBook(IEnumerable<string> drawn, IEnumerable<string> removed)
        {
            DrawnText = string.Concat(drawn);
            List<string> kept = removed.ToList();
            RemovedText = string.Concat(kept.Skip(Math.Max(0, kept.Count - MaxRemoved)));
        }

        [DataMember(Name = "drawn", Order = 1)]
        public string DrawnText { get; set; } = null!;

        [DataMember(Name = "removed", Order = 2, EmitDefaultValue = false)]
        public string RemovedText { get; set; } = null!;

        /// <summary>
        /// Nét của nhà đã trượt bao nhiêu trong khối kể từ lần vẽ đầu (<see cref="FrameSlide"/>), đổi dấu: toạ độ trong khối cộng số này ra toạ độ dùng để băm hình. Khung dài ra ở phía đầu thì
        /// nét vẫn là nét cũ, phần người dùng đã sửa trên nó còn nguyên.
        /// </summary>
        [DataMember(Name = "shiftX", Order = 3, EmitDefaultValue = false)]
        public double ShiftX { get; set; }

        [DataMember(Name = "shiftY", Order = 4, EmitDefaultValue = false)]
        public double ShiftY { get; set; }

        public Vector2 Shift
        {
            get => new Vector2(ShiftX, ShiftY);
            set => (ShiftX, ShiftY) = (value.X, value.Y);
        }

        public IReadOnlyList<string> Drawn => Split(DrawnText);

        public IReadOnlyList<string> Removed => Split(RemovedText);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            DrawnText ??= string.Empty;
            RemovedText ??= string.Empty;
        }

        private void SetDefaults()
        {
            DrawnText = string.Empty;
            RemovedText = string.Empty;
        }

        private static List<string> Split(string text)
        {
            var keys = new List<string>();
            for (int i = 0; i + ViewParts.KeyLength <= (text ?? string.Empty).Length; i += ViewParts.KeyLength)
            {
                keys.Add(text!.Substring(i, ViewParts.KeyLength));
            }

            return keys;
        }
    }

    /// <summary>Serializer sổ nét — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class PartBookStorage
    {
        /// <summary>Khóa trong extension dictionary của bản chèn.</summary>
        public const string Key = "TPA_KHUNG";

        public const string Type = "tpa.viewparts";

        public static readonly EnvelopeSerializer<PartBook> Serializer = new EnvelopeSerializer<PartBook>(Type, 1);
    }

    /// <summary>Số phận một nét đang có trong khối.</summary>
    public enum PartFate
    {
        /// <summary>Để yên (nét người dùng thêm; nét tool còn đúng; nét tool người dùng đã sửa hình).</summary>
        Keep,

        /// <summary>Xóa: nguồn của nó không còn, hoặc đã có nét mới thay.</summary>
        Erase,

        /// <summary>Bản người dùng chép ra từ nét của tool: gỡ thẻ, từ nay là nét của người dùng.</summary>
        Release,
    }

    /// <summary>Đưa một phần từ nét này sang nét kia: <see cref="ToSeen"/> = từ nét mới sang nét đang có (chữ, áo mới của tool), ngược lại = từ nét đang có sang nét mới (áo, chữ người dùng đã chọn).</summary>
    public sealed class PartTransfer
    {
        public PartTransfer(int seen, int made, bool toSeen, bool dress, bool text)
        {
            Seen = seen;
            Made = made;
            ToSeen = toSeen;
            Dress = dress;
            Text = text;
        }

        public int Seen { get; }

        public int Made { get; }

        public bool ToSeen { get; }

        public bool Dress { get; }

        public bool Text { get; }
    }

    /// <summary>Việc phải làm để khối thành hình mới mà vẫn giữ phần người dùng đã sửa.</summary>
    public sealed class PartPlan
    {
        public PartPlan(IReadOnlyList<PartFate> seen, IReadOnlyList<bool> made, IReadOnlyList<PartTransfer> transfers, IReadOnlyDictionary<int, PartMark> remarks,
            IReadOnlyList<PartMark> marks, PartBook book)
        {
            Seen = seen;
            Made = made;
            Transfers = transfers;
            Remarks = remarks;
            Marks = marks;
            Book = book;
        }

        /// <summary>Theo thứ tự nét đang có.</summary>
        public IReadOnlyList<PartFate> Seen { get; }

        /// <summary>Theo thứ tự nét vừa vẽ: true = dùng, false = bỏ (đã có nét đang dùng, hoặc người dùng đã xóa nét đó).</summary>
        public IReadOnlyList<bool> Made { get; }

        public IReadOnlyList<PartTransfer> Transfers { get; }

        /// <summary>Thẻ phải ghi lại trên nét đang có (chỉ số nét → thẻ).</summary>
        public IReadOnlyDictionary<int, PartMark> Remarks { get; }

        /// <summary>Thẻ của từng nét vừa vẽ.</summary>
        public IReadOnlyList<PartMark> Marks { get; }

        public PartBook Book { get; }
    }

    /// <summary>
    /// Nội dung khối của đường cắt, khung mặt cắt, vùng trích, trích đoạn vẽ lại bao nhiêu lần cũng giữ phần người dùng đã sửa khi mở khối (AGENTS mục 29, 37): thêm nét → còn; đổi màu,
    /// layer, dời một nét → như người dùng để; xóa nét → không vẽ lại. Chỉ nét của tool đã khác (tường đổi, tên đổi) mới thay. Nguồn của nét không còn → nét bỏ theo, kể cả nét đã sửa
    /// (như bộ triển khai, 16/12). Thuần — test <c>ViewPartsTests</c>.
    /// </summary>
    public static class ViewParts
    {
        public const int KeyLength = 10;

        /// <summary>Mã băm hình: loại nét + toạ độ (mm, làm tròn 0,1). Góc, tỷ lệ đưa vào nhân 1000.</summary>
        public static string Shape(string type, IEnumerable<double> numbers)
        {
            var text = new StringBuilder(type ?? string.Empty);
            foreach (double n in numbers ?? Enumerable.Empty<double>())
            {
                double rounded = Math.Round(n + 0.003, 1); // lệch 0,003: toạ độ chẵn 0,05 không nhảy qua lại vì sai số số học
                text.Append('|').Append((rounded == 0 ? 0 : rounded).ToString("0.0", CultureInfo.InvariantCulture));
            }

            return Short(text.ToString());
        }

        /// <summary>Mã băm chữ, áo.</summary>
        public static string Short(string value) => DeployFingerprint.Hash(value).Substring(8);

        /// <summary>Khóa của nét mang vai trò <paramref name="role"/> (nét thứ <paramref name="index"/> cùng vai trò).</summary>
        public static string Key(string role, int index = 0) => KeyOf("r|" + role, index);

        private static string KeyOf(string name, int index) =>
            DeployFingerprint.Hash(name + "|" + index.ToString(CultureInfo.InvariantCulture)).Substring(16 - KeyLength);

        /// <summary>
        /// Khóa từng nét: nét có vai trò riêng (trục 1, tên bản vẽ, mũi tên) theo vai trò — dời đi vẫn là nó; nét tường, sàn theo hình. Trùng khóa → đánh số theo thứ tự vẽ.
        /// </summary>
        public static List<string> Keys(IEnumerable<(string Role, PartLook Look)> parts)
        {
            var count = new Dictionary<string, int>(StringComparer.Ordinal);
            var keys = new List<string>();
            foreach ((string role, PartLook look) in parts)
            {
                string name = string.IsNullOrEmpty(role) ? "g|" + look.Shape : "r|" + role;
                count[name] = count.TryGetValue(name, out int n) ? n + 1 : 0;
                keys.Add(KeyOf(name, count[name]));
            }

            return keys;
        }

        /// <summary>Trong các nét tool đã vẽ có nét nào mang vai trò này không (rỗng = nét tường, sàn: nhận ra theo hình).</summary>
        public static bool Any(IEnumerable<PartMark> marks, string role) =>
            marks.Any(m => m.Key == (string.IsNullOrEmpty(role) ? KeyOf("g|" + m.Written.Shape, 0) : Key(role)));

        /// <param name="seen">Nét đang có trong khối: thẻ của tool (null = nét của người dùng) + trông ra sao.</param>
        /// <param name="made">Nét tool vừa vẽ: vai trò (rỗng = theo hình) + trông ra sao.</param>
        /// <param name="book">Sổ của lần vẽ trước (null = khối vẽ từ trước khi có sổ: thay hết).</param>
        /// <param name="sameView">Vẫn nhìn đúng chỗ cũ: nét mất đi, nét mới hiện ra là do tường, sàn dời hoặc đổi cỡ (không phải đường cắt sang chỗ khác).</param>
        public static PartPlan Plan(IReadOnlyList<(PartMark? Mark, PartLook Look)> seen, IReadOnlyList<(string Role, PartLook Look)> made, PartBook? book, bool sameView = false)
        {
            List<string> keys = Keys(made);
            List<PartMark> marks = keys.Select((k, j) => new PartMark(k, made[j].Look)).ToList();
            if (book is null || DrawnByOlderVersion(seen, made))
            {
                return new PartPlan(seen.Select(_ => PartFate.Erase).ToList(), made.Select(_ => true).ToList(), Array.Empty<PartTransfer>(), new Dictionary<int, PartMark>(), marks,
                    new PartBook(keys, Enumerable.Empty<string>()));
            }

            var fates = seen.Select(s => s.Mark is null ? PartFate.Keep : PartFate.Erase).ToList();
            var use = made.Select(_ => true).ToList();
            var transfers = new List<PartTransfer>();
            var remarks = new Dictionary<int, PartMark>();

            // Một thẻ ở nhiều nét: còn nét y nguyên → nét kia là bản người dùng chép ra; không nét nào y nguyên → các khúc của một nét bị cắt (BREAK, TRIM).
            var owned = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (IGrouping<string, int> same in Enumerable.Range(0, seen.Count).Where(i => seen[i].Mark != null).GroupBy(i => seen[i].Mark!.Key, StringComparer.Ordinal))
            {
                List<int> intact = same.Where(i => seen[i].Look.Shape == seen[i].Mark!.Written.Shape).ToList();
                owned[same.Key] = intact.Count > 0 ? intact.OrderBy(i => seen[i].Look.Same(seen[i].Mark!.Written) ? 0 : 1).Take(1).ToList() : same.ToList();
                foreach (int copy in same.Except(owned[same.Key]))
                {
                    fates[copy] = PartFate.Release;
                }
            }

            var gone = new HashSet<string>(book.Drawn.Where(k => !owned.ContainsKey(k)).Concat(book.Removed), StringComparer.Ordinal);
            List<string> removed = book.Removed.Concat(book.Drawn).Where(k => gone.Remove(k)).ToList(); // giữ thứ tự cũ → mới, mỗi khóa một lần
            gone.UnionWith(removed);
            for (int j = 0; j < made.Count; j++)
            {
                if (gone.Contains(keys[j]))
                {
                    use[j] = false;
                    continue;
                }

                if (!owned.TryGetValue(keys[j], out List<int>? parts))
                {
                    continue;
                }

                PartLook now = made[j].Look;
                foreach (int i in parts)
                {
                    PartLook look = seen[i].Look, written = seen[i].Mark!.Written;
                    bool dressed = look.Dress != written.Dress, worded = look.Text != written.Text; // người dùng đã đổi áo, đổi chữ
                    bool keep = look.Shape != written.Shape || (look.Shape == now.Shape && (dressed || look.Dress == now.Dress) && (worded || look.Text == now.Text));
                    if (!keep)
                    {
                        if (dressed || worded)
                        {
                            transfers.Add(new PartTransfer(i, j, toSeen: false, dressed, worded));
                        }

                        continue; // nét mới thay, mặc áo người dùng đã chọn
                    }

                    fates[i] = PartFate.Keep;
                    use[j] = false;
                    bool dress = !dressed && look.Dress != now.Dress, text = !worded && look.Text != now.Text;
                    if (dress || text)
                    {
                        transfers.Add(new PartTransfer(i, j, toSeen: true, dress, text));
                    }

                    if (!written.Same(now))
                    {
                        remarks[i] = marks[j];
                    }
                }
            }

            Dictionary<int, int> heirs = Heirs(seen, fates, made.Select((m, j) => use[j] && m.Role.Length == 0 && !owned.ContainsKey(keys[j]) ? m.Look : null).ToList(), keys, sameView);
            transfers.AddRange(heirs.OrderBy(h => h.Key).Where(h => seen[h.Value].Look.Dress != seen[h.Value].Mark!.Written.Dress)
                .Select(h => new PartTransfer(h.Value, h.Key, toSeen: false, dress: true, text: false)));
            return new PartPlan(fates, use, transfers, remarks, marks, new PartBook(keys.Where(k => !gone.Contains(k)), removed));
        }

        /// <summary>
        /// Tường dài ra, dời đi thì nét của nó có mã hình mới: nét cũ bỏ, nét mới vẽ. Tìm nét mới nào nối tiếp nét cũ nào để màu, layer người dùng đã chọn đi theo. Hai cách: nằm chồng lên nhau quá
        /// nửa; hoặc (<paramref name="sameView"/>) cùng cỡ, cùng số lượng → ghép theo thứ tự trái sang phải, dưới lên trên.
        /// </summary>
        /// <param name="fresh">Theo thứ tự nét vừa vẽ; null = không phải nét mới.</param>
        /// <returns>Nét mới → nét cũ.</returns>
        private static Dictionary<int, int> Heirs(IReadOnlyList<(PartMark? Mark, PartLook Look)> seen, IReadOnlyList<PartFate> fates, IReadOnlyList<PartLook?> fresh, IEnumerable<string> keys, bool sameView)
        {
            var heirs = new Dictionary<int, int>();
            var drawn = new HashSet<string>(keys, StringComparer.Ordinal);
            List<int> gone = Enumerable.Range(0, seen.Count).Where(i => fates[i] == PartFate.Erase && seen[i].Mark is PartMark mark && !drawn.Contains(mark.Key) && seen[i].Look.Box != null).ToList();
            if (!gone.Any(i => seen[i].Look.Dress != seen[i].Mark!.Written.Dress))
            {
                return heirs; // người dùng chưa tô nét nào trong số đó
            }

            ILookup<string, int> byDress = gone.ToLookup(i => seen[i].Mark!.Written.Dress, StringComparer.Ordinal); // tường với tường, tô với tô
            List<int> left = Enumerable.Range(0, fresh.Count).Where(j => fresh[j]?.Box != null).ToList();
            foreach (int j in left.ToList())
            {
                (int at, double share) = byDress[fresh[j]!.Dress].Select(i => (i, Share: Overlap(seen[i].Look.Box!.Value, fresh[j]!.Box!.Value))).OrderByDescending(p => p.Share).FirstOrDefault();
                if (share >= 0.5)
                {
                    heirs[j] = at;
                    left.Remove(j);
                }
            }

            if (!sameView)
            {
                return heirs;
            }

            var taken = new HashSet<int>(heirs.Values);
            Dictionary<(string, double, double), List<int>> moved = left.GroupBy(j => Size(fresh[j]!, fresh[j]!.Dress)).ToDictionary(g => g.Key, g => g.OrderBy(j => Corner(fresh[j]!)).ToList());
            foreach (IGrouping<(string, double, double), int> same in gone.Where(i => !taken.Contains(i)).GroupBy(i => Size(seen[i].Look, seen[i].Mark!.Written.Dress)))
            {
                if (moved.TryGetValue(same.Key, out List<int>? now) && now.Count == same.Count())
                {
                    foreach ((int i, int j) in same.OrderBy(i => Corner(seen[i].Look)).Zip(now, (i, j) => (i, j)))
                    {
                        heirs[j] = i;
                    }
                }
            }

            return heirs;
        }

        private static (string, double, double) Size(PartLook look, string dress)
        {
            (Vector2 min, Vector2 max) = look.Box!.Value;
            return (dress, Math.Round(max.X - min.X), Math.Round(max.Y - min.Y));
        }

        private static (double, double) Corner(PartLook look) => (Math.Round(look.Box!.Value.Min.X), Math.Round(look.Box!.Value.Min.Y));

        /// <summary>Phần chồng nhau so với cái ngắn hơn, lấy chiều chồng ít hơn (0…1). Hai nét cùng đứng (cùng ngang) nằm sát nhau ≤ 4 mm coi như chồng; nét đứng với nét ngang → 0.</summary>
        private static double Overlap((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b)
        {
            double Along(double a0, double a1, double b0, double b1)
            {
                double common = Math.Min(a1, b1) - Math.Max(a0, b0);
                bool thin = a1 - a0 <= Tolerance.Draft;
                return thin != (b1 - b0 <= Tolerance.Draft) ? 0 : thin ? (common >= -Tolerance.Draft ? 1 : 0) : Math.Max(0, common / Math.Min(a1 - a0, b1 - b0));
            }

            return Math.Min(Along(a.Min.X, a.Max.X, b.Min.X, b.Max.X), Along(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y));
        }

        /// <summary>
        /// Đường cắt dài ra, dời dọc chính nó (<see cref="FrameSlide.Section"/>): nhà có thật sự đứng yên không. Có thì nét vẽ lại khớp nét cũ khi tính theo chỗ đã trượt; dời cả mặt bằng cùng đường
        /// cắt thì ngược lại, nét khớp ngay khi chưa trượt.
        /// </summary>
        /// <param name="seen">Hình của các nét đang có, lúc tool vẽ.</param>
        /// <param name="still">Hình của nét vừa vẽ, tính như khối không trượt.</param>
        /// <param name="slid">Hình của nét vừa vẽ, tính theo chỗ đã trượt.</param>
        public static bool Slid(IEnumerable<string> seen, IEnumerable<string> still, IEnumerable<string> slid)
        {
            var shapes = new HashSet<string>(seen, StringComparer.Ordinal);
            return slid.Count(shapes.Contains) > still.Count(shapes.Contains);
        }

        /// <summary>
        /// Máy khác còn dùng bản tool trước khi có thẻ nét vừa vẽ lại khối: sổ còn nhưng không nét nào có thẻ, mà quá nửa đúng là nét tool sẽ vẽ → thay hết như khối cũ, không nhận nhầm
        /// là nét của người dùng (nhận nhầm thì khối đứng yên mãi).
        /// </summary>
        private static bool DrawnByOlderVersion(IReadOnlyList<(PartMark? Mark, PartLook Look)> seen, IReadOnlyList<(string Role, PartLook Look)> made)
        {
            if (seen.Count == 0 || seen.Any(s => s.Mark != null))
            {
                return false;
            }

            var shapes = new HashSet<string>(made.Select(m => m.Look.Shape), StringComparer.Ordinal);
            return seen.Count(s => shapes.Contains(s.Look.Shape)) * 2 > seen.Count;
        }
    }
}
