using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Cửa của đối tác vẽ bằng NÉT RỜI (cánh, cung, khuôn — chưa phải block; V7-3, spec docs/specs/project/normalize.md mục 3): các nét chạm / sát nhau gom thành CỤM, mỗi cụm là
    /// một ứng viên cửa. "Mẫu" của cụm = layer + số nét thẳng / cung (không phụ thuộc xoay, lật, cỡ) — đóng vai tên block trong sổ mẫu cửa.
    /// </summary>
    public static class XrefDoorClusters
    {
        /// <summary>Hai nét cách nhau tới mức này vẫn là một cửa (khuôn và cánh vẽ hở nhau vài chục mm).</summary>
        public const double Gap = 50;

        /// <summary>Cụm lớn hơn mức này (một chiều) không phải cửa — nét cùng layer nối dài cả mặt bằng.</summary>
        public const double MaxSize = 4500;

        private const string Prefix = "*NET ";

        /// <summary>
        /// Gom đối tượng rời thành cụm: <paramref name="items"/>[i] = các nét của đối tượng thứ i (toạ độ bản vẽ). Hai đối tượng cách nhau ≤ <paramref name="gap"/> (đo theo nét
        /// thật, không theo khung bao) thuộc cùng cụm. Trả các cụm (chỉ số tăng dần), cụm xếp theo chỉ số nhỏ nhất.
        /// </summary>
        public static List<List<int>> Group(IReadOnlyList<IReadOnlyList<DoorSampleShape>> items, double gap = Gap)
        {
            if (items is null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            int n = items.Count;
            var lines = new List<List<Segment2>>(n);
            var boxes = new List<(Vector2 Min, Vector2 Max)>(n);
            for (int i = 0; i < n; i++)
            {
                List<Segment2> own = Segments(items[i]);
                lines.Add(own);
                boxes.Add(BoxOf(own));
            }

            int[] parent = Enumerable.Range(0, n).ToArray();
            int Root(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }

                return i;
            }

            // Quét theo X: chỉ so các đối tượng có khung bao gần nhau.
            List<int> order = Enumerable.Range(0, n).Where(i => lines[i].Count > 0).OrderBy(i => boxes[i].Min.X).ToList();
            for (int a = 0; a < order.Count; a++)
            {
                int i = order[a];
                for (int b = a + 1; b < order.Count; b++)
                {
                    int j = order[b];
                    if (boxes[j].Min.X > boxes[i].Max.X + gap)
                    {
                        break;
                    }

                    if (boxes[j].Min.Y > boxes[i].Max.Y + gap || boxes[i].Min.Y > boxes[j].Max.Y + gap || Root(i) == Root(j))
                    {
                        continue;
                    }

                    if (Near(lines[i], lines[j], gap))
                    {
                        parent[Root(j)] = Root(i);
                    }
                }
            }

            var clusters = new Dictionary<int, List<int>>();
            foreach (int i in Enumerable.Range(0, n).Where(i => lines[i].Count > 0))
            {
                int root = Root(i);
                if (!clusters.TryGetValue(root, out List<int>? list))
                {
                    clusters[root] = list = new List<int>();
                }

                list.Add(i);
            }

            return clusters.Values.OrderBy(c => c[0]).ToList();
        }

        /// <summary>Cụm vừa cỡ một cửa (khung bao mỗi chiều ≤ <see cref="MaxSize"/>).</summary>
        public static bool DoorSized(IEnumerable<DoorSampleShape> shapes)
        {
            (Vector2 min, Vector2 max) = BoxOf(Segments(shapes?.ToList() ?? new List<DoorSampleShape>()));
            return max.X - min.X <= MaxSize && max.Y - min.Y <= MaxSize && (max.X > min.X || max.Y > min.Y);
        }

        /// <summary>Tên mẫu của một cụm nét: <c>*NET &lt;layer&gt; &lt;số nét thẳng&gt;L&lt;số cung&gt;A</c> (dấu * đứng đầu — không trùng tên block nào).</summary>
        public static string SampleKey(string? layer, IEnumerable<DoorSampleShape>? shapes)
        {
            int straight = 0, arcs = 0;
            foreach (DoorSampleShape shape in (shapes ?? Enumerable.Empty<DoorSampleShape>()).Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int count = loop.Count;
                    for (int i = 0; i < count; i++)
                    {
                        if (i + 1 >= count && !shape.Closed)
                        {
                            break;
                        }

                        if (Math.Abs(loop[i].Bulge) > 1e-9)
                        {
                            arcs++;
                        }
                        else
                        {
                            straight++;
                        }
                    }
                }
            }

            return Prefix + (layer ?? string.Empty).Trim() + " " + straight.ToString(CultureInfo.InvariantCulture) + "L" + arcs.ToString(CultureInfo.InvariantCulture) + "A";
        }

        /// <summary>Mẫu là cụm nét rời (không phải block).</summary>
        public static bool IsLoose(string? sample) => (sample ?? string.Empty).StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>Tên mẫu cho người đọc (mô tả kiểu cửa, dòng lệnh): block → tên block; cụm nét → "Nét &lt;layer&gt;".</summary>
        public static string Label(string? sample)
        {
            string text = sample ?? string.Empty;
            if (!IsLoose(text))
            {
                return text;
            }

            string rest = text.Substring(Prefix.Length);
            int cut = rest.LastIndexOf(' ');
            return "Nét " + (cut > 0 ? rest.Substring(0, cut) : rest);
        }

        private static List<Segment2> Segments(IReadOnlyList<DoorSampleShape>? shapes)
        {
            var result = new List<Segment2>();
            foreach (DoorSampleShape shape in (shapes ?? new List<DoorSampleShape>()).Where(s => s != null && !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    List<Vector2> points = DoorSamples.Flatten(loop, shape.Closed, 5);
                    for (int i = 0; i + 1 < points.Count; i++)
                    {
                        result.Add(new Segment2(points[i], points[i + 1]));
                    }

                    if (shape.Closed && points.Count > 2 && !points[0].IsEqualTo(points[points.Count - 1]))
                    {
                        result.Add(new Segment2(points[points.Count - 1], points[0]));
                    }
                }
            }

            return result;
        }

        private static (Vector2 Min, Vector2 Max) BoxOf(List<Segment2> lines)
        {
            if (lines.Count == 0)
            {
                return (Vector2.Zero, Vector2.Zero);
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (Segment2 line in lines)
            {
                foreach (Vector2 p in new[] { line.Start, line.End })
                {
                    minX = Math.Min(minX, p.X);
                    minY = Math.Min(minY, p.Y);
                    maxX = Math.Max(maxX, p.X);
                    maxY = Math.Max(maxY, p.Y);
                }
            }

            return (new Vector2(minX, minY), new Vector2(maxX, maxY));
        }

        private static bool Near(List<Segment2> a, List<Segment2> b, double gap)
        {
            foreach (Segment2 s in a)
            {
                foreach (Segment2 t in b)
                {
                    if (Distance(s, t) <= gap)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Khoảng cách hai đoạn thẳng: cắt nhau = 0; không thì nhỏ nhất của bốn khoảng cách đầu mút → đoạn kia.</summary>
        private static double Distance(Segment2 a, Segment2 b)
        {
            if (Crosses(a, b))
            {
                return 0;
            }

            return Math.Min(Math.Min(b.DistanceTo(a.Start), b.DistanceTo(a.End)), Math.Min(a.DistanceTo(b.Start), a.DistanceTo(b.End)));
        }

        private static bool Crosses(Segment2 a, Segment2 b)
        {
            double Side(Vector2 p, Vector2 q, Vector2 r) => ((q.X - p.X) * (r.Y - p.Y)) - ((q.Y - p.Y) * (r.X - p.X));
            double d1 = Side(b.Start, b.End, a.Start);
            double d2 = Side(b.Start, b.End, a.End);
            double d3 = Side(a.Start, a.End, b.Start);
            double d4 = Side(a.Start, a.End, b.End);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }
    }

    /// <summary>Một ứng viên cửa đã dò được ô trên tường: chỉ số (do lệnh đặt), mẫu (tên block gốc / <see cref="XrefDoorClusters.SampleKey"/>), layer, bề rộng ô, bề sâu hình mặt bằng.</summary>
    public sealed class XrefDoorCandidate
    {
        public XrefDoorCandidate(int index, string sample, string layer, double width, double depth)
        {
            Index = index;
            Sample = sample ?? string.Empty;
            Layer = layer ?? string.Empty;
            Width = DoorSamples.RoundWidth(width);
            Depth = depth;
        }

        public int Index { get; }

        public string Sample { get; }

        public string Layer { get; }

        /// <summary>Bề rộng ô cửa (đã làm tròn như kiểu cửa).</summary>
        public double Width { get; }

        /// <summary>Bề sâu hình mặt bằng (khuôn đầy tường / sát một mặt — cùng mẫu cùng rộng khác sâu là kiểu khác).</summary>
        public double Depth { get; }
    }

    /// <summary>
    /// Một NHÓM cửa trong lượt chuẩn hóa (V7-3, V7-3b): các cửa sẽ thành cùng MỘT kiểu cửa (một mã). Tool tự chia theo mẫu + bề rộng; người dùng đổi loại / cao / bậu / mã, thêm
    /// bớt cửa bằng quét chọn, hoặc bỏ qua cả nhóm.
    /// </summary>
    public sealed class XrefDoorGroup
    {
        /// <summary>Mẫu của cửa đầu nhóm (đặt tên mô tả kiểu mới).</summary>
        public string Sample { get; set; } = string.Empty;

        /// <summary><see cref="XrefDoorKind"/> (không gồm Skip — xem <see cref="Skip"/>).</summary>
        public string Kind { get; set; } = XrefDoorKind.Door;

        public double Height { get; set; }

        public double Sill { get; set; }

        /// <summary>Mã kiểu cửa (D1, S2…).</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Id kiểu cửa ĐÃ CÓ mà nhóm dùng lại; trống = tạo kiểu mới với <see cref="Code"/>.</summary>
        public string TypeId { get; set; } = string.Empty;

        /// <summary>Bề rộng của kiểu (cửa đầu nhóm); từng cửa vẫn giữ bề rộng ô riêng.</summary>
        public double Width { get; set; }

        /// <summary>Nhóm không phải cửa — giữ nét gốc.</summary>
        public bool Skip { get; set; }

        /// <summary>Người dùng tự gõ mã → đổi loại / cỡ không tự đổi mã.</summary>
        public bool CodeTyped { get; set; }

        /// <summary>Chỉ số ứng viên (<see cref="XrefDoorCandidate.Index"/>).</summary>
        public List<int> Members { get; } = new List<int>();
    }

    /// <summary>Luật chia nhóm cửa khi chuẩn hóa (thuần — lệnh chỉ hỏi và vẽ).</summary>
    public static class XrefDoorGroups
    {
        /// <summary>
        /// Tự chia nhóm: cùng mẫu + cùng bề rộng + cùng bề sâu hình = một nhóm. Thông số lấy từ sổ mẫu (đã hỏi lần trước): loại / cao / bậu, kiểu cửa đã tạo cho cỡ đó (dùng lại mã);
        /// mẫu mới → đoán loại theo tên block / layer, cao / bậu mặc định, mã kế tiếp; mẫu đã đánh dấu "bỏ qua" → nhóm bỏ qua sẵn.
        /// </summary>
        public static List<XrefDoorGroup> Build(IEnumerable<XrefDoorCandidate> candidates, IEnumerable<XrefDoorMap>? maps, IReadOnlyList<DoorType>? types)
        {
            if (candidates is null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            var groups = new List<XrefDoorGroup>();
            var byKey = new Dictionary<string, XrefDoorGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (XrefDoorCandidate candidate in candidates)
            {
                string key = candidate.Sample + "|" + candidate.Width.ToString("0.#", CultureInfo.InvariantCulture) + "|"
                    + Math.Round(candidate.Depth / 10).ToString(CultureInfo.InvariantCulture);
                if (!byKey.TryGetValue(key, out XrefDoorGroup? group))
                {
                    group = Start(candidate, XrefDoors.Find(maps, candidate.Sample), types, groups);
                    byKey[key] = group;
                    groups.Add(group);
                }

                group.Members.Add(candidate.Index);
            }

            return groups;
        }

        /// <summary>Nhóm chứa ứng viên; null = không thuộc nhóm nào.</summary>
        public static XrefDoorGroup? Of(IEnumerable<XrefDoorGroup>? groups, int candidate) => groups?.FirstOrDefault(g => g.Members.Contains(candidate));

        /// <summary>Mã kế tiếp theo loại: lớn hơn mọi mã cùng tiền tố của bộ kiểu cửa VÀ của các nhóm đang chờ (trừ <paramref name="except"/>).</summary>
        public static string NextCode(IEnumerable<DoorType>? types, IEnumerable<XrefDoorGroup>? groups, string kind, XrefDoorGroup? except = null)
        {
            IEnumerable<DoorType> pending = (groups ?? Enumerable.Empty<XrefDoorGroup>())
                .Where(g => !ReferenceEquals(g, except) && g.Code.Length > 0)
                .Select(g => new DoorType { Code = g.Code });
            return XrefDoors.NextCode((types ?? Enumerable.Empty<DoorType>()).Concat(pending), kind);
        }

        /// <summary>
        /// Quét chọn thêm / bớt cửa của nhóm đang chọn (V7-3b): cửa ĐANG trong nhóm → ra khỏi nhóm, thành MỘT nhóm mới cùng thông số, mã kế tiếp (ca "mặt bằng giống, mặt đứng
        /// khác"); cửa NGOÀI nhóm → vào nhóm (nhận loại / cao / bậu / mã của nhóm). Quét trúng TẤT CẢ cửa của nhóm mà không thêm cửa nào → không đổi gì. Nhóm khác hết cửa → bỏ.
        /// Trả nhóm mới tách ra (null = không tách).
        /// </summary>
        public static XrefDoorGroup? Toggle(List<XrefDoorGroup> groups, XrefDoorGroup current, IEnumerable<int> swept, IReadOnlyList<DoorType>? types)
        {
            if (groups is null)
            {
                throw new ArgumentNullException(nameof(groups));
            }

            if (current is null)
            {
                throw new ArgumentNullException(nameof(current));
            }

            var picked = new HashSet<int>(swept ?? Enumerable.Empty<int>());
            List<int> leaving = current.Members.Where(picked.Contains).ToList();
            List<int> joining = picked.Where(i => !current.Members.Contains(i) && Of(groups, i) != null).ToList();
            if (leaving.Count == current.Members.Count && joining.Count == 0)
            {
                return null; // quét cả nhóm: tách ra thì vẫn là chính nhóm đó
            }

            XrefDoorGroup? split = null;
            if (leaving.Count > 0)
            {
                current.Members.RemoveAll(leaving.Contains);
                split = new XrefDoorGroup
                {
                    Sample = current.Sample,
                    Kind = current.Kind,
                    Height = current.Height,
                    Sill = current.Sill,
                    Width = current.Width,
                    Skip = current.Skip,
                };
                split.Members.AddRange(leaving);
                groups.Add(split);
                split.Code = NextCode(types, groups, split.Kind, split);
            }

            foreach (int index in joining)
            {
                Of(groups, index)!.Members.Remove(index);
                current.Members.Add(index);
            }

            groups.RemoveAll(g => g.Members.Count == 0);
            return split;
        }

        /// <summary>Đổi loại: cao / bậu về mặc định của loại mới, không còn dùng lại kiểu cũ; mã tự đổi theo tiền tố mới (trừ khi người dùng đã gõ mã).</summary>
        public static void SetKind(IEnumerable<XrefDoorGroup> groups, XrefDoorGroup group, string kind, IReadOnlyList<DoorType>? types)
        {
            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            string next = XrefDoorKind.Normalize(kind);
            if (next == XrefDoorKind.Skip)
            {
                group.Skip = true;
                return;
            }

            group.Skip = false;
            if (next == group.Kind)
            {
                return;
            }

            group.Kind = next;
            (group.Height, group.Sill) = XrefDoorKind.Defaults(next);
            Detach(groups, group, types);
        }

        /// <summary>Đổi cao / bậu: nhóm đang dùng lại kiểu đã có → thành kiểu mới, mã mới (không đổi nghĩa mã đã thống kê).</summary>
        public static void SetSize(IEnumerable<XrefDoorGroup> groups, XrefDoorGroup group, double height, double sill, IReadOnlyList<DoorType>? types)
        {
            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            if (!(height > 0) || sill < 0 || (Math.Abs(height - group.Height) < 0.5 && Math.Abs(sill - group.Sill) < 0.5))
            {
                return;
            }

            group.Height = height;
            group.Sill = sill;
            if (group.TypeId.Length > 0)
            {
                Detach(groups, group, types);
            }
        }

        /// <summary>
        /// Người dùng gõ mã: trùng mã một NHÓM khác đang chờ → hai nhóm gộp làm một (trả nhóm kia); trùng mã kiểu cửa đã có CÙNG bề rộng → dùng lại kiểu đó (loại / cao / bậu
        /// theo kiểu); trùng mã kiểu đã có khác bề rộng → lỗi (<paramref name="error"/>), giữ mã cũ; mã chưa ai dùng → kiểu mới mang mã đó. Trả nhóm sau khi đổi.
        /// </summary>
        public static XrefDoorGroup SetCode(List<XrefDoorGroup> groups, XrefDoorGroup group, string? code, IReadOnlyList<DoorType>? types, out string? error)
        {
            if (groups is null)
            {
                throw new ArgumentNullException(nameof(groups));
            }

            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            error = null;
            string text = (code ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                error = "Mã không được trống";
                return group;
            }

            if (string.Equals(text, group.Code, StringComparison.OrdinalIgnoreCase))
            {
                return group;
            }

            XrefDoorGroup? other = groups.FirstOrDefault(g => !ReferenceEquals(g, group) && !g.Skip && string.Equals(g.Code, text, StringComparison.OrdinalIgnoreCase));
            if (other != null)
            {
                other.Members.AddRange(group.Members);
                group.Members.Clear();
                groups.Remove(group);
                return other;
            }

            DoorType? known = (types ?? new List<DoorType>()).FirstOrDefault(t => string.Equals(t.Code, text, StringComparison.OrdinalIgnoreCase));
            if (known != null)
            {
                if (Math.Abs(known.Width - group.Width) > 0.5)
                {
                    error = $"Mã {known.Code} đang là kiểu {known.Width:0.#}×{known.Height:0.#}";
                    return group;
                }

                group.Code = known.Code;
                group.TypeId = known.Id;
                group.Kind = KindOf(known);
                group.Height = known.Height;
                group.Sill = known.SillHeight;
                group.Skip = false;
                group.CodeTyped = true;
                return group;
            }

            group.Code = text;
            group.TypeId = string.Empty;
            group.CodeTyped = true;
            return group;
        }

        /// <summary>Nhãn ảo cạnh một cửa: <c>D1 · 900×2200</c> (bề rộng của CHÍNH cửa đó); nhóm bỏ qua → "Bỏ qua".</summary>
        public static string Label(XrefDoorGroup group, double width)
        {
            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            return group.Skip
                ? "Bỏ qua"
                : string.Format(CultureInfo.InvariantCulture, "{0} · {1:0.#}×{2:0.#}", group.Code, DoorSamples.RoundWidth(width), group.Height);
        }

        /// <summary>
        /// Kiểu cửa của nhóm lúc vẽ: nhóm dùng lại kiểu còn trong bộ → kiểu đó; không → tạo kiểu mới mang mã của nhóm (mã đã có kiểu khác dùng → mã kế tiếp), cao / bậu của nhóm,
        /// mẫu mặt bằng <paramref name="plan"/>; ghi <see cref="XrefDoorGroup.TypeId"/> để các cửa sau của nhóm dùng chung.
        /// </summary>
        public static DoorType Resolve(XrefDoorGroup group, IEnumerable<XrefDoorGroup>? groups, List<DoorType> types, DoorSample? plan, ProjectSettings? project, string? placement, out bool created)
        {
            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            created = false;
            if (DoorTypeRules.Find(types, group.TypeId) is DoorType known)
            {
                return known;
            }

            if (group.Code.Length == 0 || types.Any(t => string.Equals(t.Code, group.Code, StringComparison.OrdinalIgnoreCase)))
            {
                group.Code = NextCode(types, groups, group.Kind, group);
            }

            DoorType type = XrefDoors.CreateType(XrefDoorClusters.Label(group.Sample), group.Kind, group.Height, group.Sill, group.Code, types,
                group.Width > 0 ? group.Width : plan?.ForWidth ?? 0, plan, project, placement);
            group.TypeId = type.Id;
            created = true;
            return type;
        }

        /// <summary>
        /// Ghi nhóm vào sổ mẫu (chạy lại không hỏi lại — V7-3 mục 5): mẫu <paramref name="sample"/> nhớ loại / cao / bậu của nhóm và kiểu cửa cho bề rộng
        /// <paramref name="width"/> (một mẫu một bề rộng có thể có NHIỀU kiểu — mặt bằng giống, mặt đứng khác); nhóm bỏ qua → mẫu đánh dấu bỏ qua (chỉ khi mẫu chưa có kiểu nào).
        /// </summary>
        public static XrefDoorMap Remember(List<XrefDoorMap> maps, string sample, XrefDoorGroup group, double width)
        {
            if (maps is null)
            {
                throw new ArgumentNullException(nameof(maps));
            }

            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            XrefDoorMap? map = XrefDoors.Find(maps, sample);
            if (map is null)
            {
                maps.Add(map = new XrefDoorMap { Block = sample ?? string.Empty });
                map.Kind = group.Skip ? XrefDoorKind.Skip : group.Kind;
            }

            if (group.Skip)
            {
                if (map.Sizes.Count == 0)
                {
                    map.Kind = XrefDoorKind.Skip;
                }

                return map;
            }

            map.Kind = group.Kind;
            map.Height = group.Height;
            map.Sill = group.Sill;
            double w = DoorSamples.RoundWidth(width);
            if (group.TypeId.Length > 0 && !map.Sizes.Any(s => Math.Abs(s.Width - w) < 0.5 && s.TypeId == group.TypeId))
            {
                map.Sizes.Insert(0, new XrefDoorSize { Width = w, TypeId = group.TypeId }); // lần chạy sau: cỡ này mặc định ra kiểu vừa chọn
            }

            return map;
        }

        private static XrefDoorGroup Start(XrefDoorCandidate candidate, XrefDoorMap? map, IReadOnlyList<DoorType>? types, List<XrefDoorGroup> groups)
        {
            var group = new XrefDoorGroup { Sample = candidate.Sample, Width = candidate.Width };
            bool known = map != null && map.Kind != XrefDoorKind.Skip;
            group.Skip = map != null && map.Kind == XrefDoorKind.Skip;
            group.Kind = known ? map!.Kind : XrefDoorKind.Guess(XrefDoorClusters.IsLoose(candidate.Sample) ? null : candidate.Sample, candidate.Layer);
            (group.Height, group.Sill) = known ? (map!.Height, map.Sill) : XrefDoorKind.Defaults(group.Kind);
            if (known)
            {
                foreach (XrefDoorSize size in map!.Sizes.Where(s => Math.Abs(s.Width - candidate.Width) < 0.5))
                {
                    if (DoorTypeRules.Find(types, size.TypeId) is DoorType type && SameDepth(type, candidate.Depth)
                        && !groups.Any(g => g.TypeId == type.Id))
                    {
                        group.TypeId = type.Id;
                        group.Code = type.Code;
                        group.Height = type.Height;
                        group.Sill = type.SillHeight;
                        return group;
                    }
                }
            }

            group.Code = NextCode(types, groups, group.Kind);
            return group;
        }

        private static bool SameDepth(DoorType type, double depth)
        {
            DoorSample? own = type.Style?.Sample(DoorViewKind.Plan);
            return own is null || !(depth > 0) || Math.Abs(own.Depth - depth) <= 5;
        }

        private static void Detach(IEnumerable<XrefDoorGroup> groups, XrefDoorGroup group, IReadOnlyList<DoorType>? types)
        {
            group.TypeId = string.Empty;
            if (!group.CodeTyped || group.Code.Length == 0 || (types ?? new List<DoorType>()).Any(t => string.Equals(t.Code, group.Code, StringComparison.OrdinalIgnoreCase)))
            {
                group.CodeTyped = false;
                group.Code = NextCode(types, groups, group.Kind, group);
            }
        }

        private static string KindOf(DoorType type) =>
            type.Symbol == DoorSymbol.Window ? XrefDoorKind.Window : type.Symbol == DoorSymbol.Hole ? XrefDoorKind.Hole : XrefDoorKind.Door;
    }
}
