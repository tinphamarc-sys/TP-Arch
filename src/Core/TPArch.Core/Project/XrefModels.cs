using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// X5 (spec <c>docs/specs/project/xref-normalize.md</c> — "Triển khai trên file tổng"): cấu kiện tool nằm TRONG xref đã chuẩn hóa được đọc như cấu kiện của file tổng —
    /// toạ độ qua bản chèn xref (điểm đặt, xoay, lật), tầng theo tầng đã nhớ của xref (câu 7). Dữ liệu gốc trong xref không bao giờ bị ghi.
    /// </summary>
    public static class XrefModelRules
    {
        /// <summary>Sai số tỷ lệ bản chèn: xref phải chèn tỷ lệ 1 (đơn vị mm — mục "An toàn" của spec); khác → không đọc (bề dày tường không co giãn).</summary>
        public const double ScaleTolerance = 1e-6;

        /// <summary>Bản chèn xref có đọc được cấu kiện không: tỷ lệ đều = 1 (lật được).</summary>
        public static bool Readable(double scaleX, double scaleY) =>
            Math.Abs(Math.Abs(scaleX) - 1) <= ScaleTolerance && Math.Abs(Math.Abs(scaleY) - 1) <= ScaleTolerance;

        /// <summary>
        /// Hậu tố mã cấu kiện cho bản chèn thứ <paramref name="index"/> (0 = bản đầu) của CÙNG một FILE xref — hai bản chèn không trùng mã tường / cửa, kể cả khi file tổng có hai
        /// block xref khác tên cùng trỏ một file (ảnh 10/12: MB_KT_T1_v2 + KIMTON_T1_MB → cửa D3 hai chỗ cùng mã, mẫu cửa vẽ lệch chỗ). Bản đầu giữ nguyên mã.
        /// </summary>
        public static string Suffix(int index, long handle) =>
            index <= 0 ? string.Empty : "@" + handle.ToString("X", CultureInfo.InvariantCulture);

        /// <summary>
        /// Câu báo khi quét không ra cửa mà bản vẽ có xref chèn tỷ lệ khác 1 (14/12 — thử thấy: đơn vị hai file khác nhau thì AutoCAD tự phóng xref ×25,4 / ×0,001…, tool bỏ qua
        /// cả xref đó mà chỉ báo "không có cửa"). Rỗng khi không có xref nào như vậy. Tối đa 3 tên.
        /// </summary>
        public static string ScaleNote(IEnumerable<(string Name, double Scale)>? scaled)
        {
            List<(string Name, double Scale)> items = (scaled ?? Enumerable.Empty<(string, double)>()).Where(x => !Readable(x.Scale, x.Scale))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (items.Count == 0)
            {
                return string.Empty;
            }

            string names = string.Join(", ", items.Take(3).Select(x => $"{x.Name} (×{Math.Abs(x.Scale).ToString("0.####", CultureInfo.InvariantCulture).Replace('.', ',')})"));
            return $"xref {names} đang chèn tỷ lệ khác 1 — thường do đơn vị hai file khác nhau (INSUNITS); tool chỉ đọc cửa của xref chèn tỷ lệ 1";
        }

        /// <summary>
        /// Hậu tố mã cấu kiện của xref NẰM SÂU (trong block / lồng xref — 14/12): chuỗi handle các bản chèn từ Model xuống, ngăn bằng ".". Hai bản chèn của cùng một block chứa xref
        /// → hai chuỗi khác nhau → mã cửa không trùng; luôn có hậu tố (không chiếm mã gốc của xref chèn thẳng ở Model). Chuỗi rỗng → rỗng.
        /// </summary>
        public static string NestedSuffix(IEnumerable<long> chain)
        {
            List<long> handles = (chain ?? Enumerable.Empty<long>()).ToList();
            return handles.Count == 0 ? string.Empty : "@" + string.Join(".", handles.Select(h => h.ToString("X", CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Khóa FILE của một block xref (đếm bản chèn, gộp sửa cửa): đường dẫn đã tìm thấy (đầy đủ) trước, rồi đường dẫn lưu trong file tổng, cuối cùng tên block. Không phân biệt
        /// hoa / thường, "/" = "\".
        /// </summary>
        public static string FileKey(string? resolved, string? pathName, string block)
        {
            string raw = !string.IsNullOrWhiteSpace(resolved) ? resolved! : !string.IsNullOrWhiteSpace(pathName) ? pathName! : "#" + (block ?? string.Empty);
            return raw.Trim().Replace('/', '\\').ToUpperInvariant();
        }

        /// <summary>
        /// Sửa cửa đang chờ của block xref <paramref name="block"/>: sửa ghi dưới chính tên đó trước, rồi sửa ghi dưới tên block KHÁC cùng trỏ một file (<paramref name="sameFile"/>) —
        /// cùng một cửa trong file thì mọi bản chèn hiện giống nhau, dù panel ghi sửa dưới tên nào.
        /// </summary>
        public static List<XrefDoorEdit> DoorEdits(XrefNormalizeSettings? memory, string block, IEnumerable<string>? sameFile)
        {
            var result = new List<XrefDoorEdit>();
            if (memory is null)
            {
                return result;
            }

            result.AddRange(XrefNormalize.Find(memory, block)?.DoorEdits ?? new List<XrefDoorEdit>());
            foreach (string other in (sameFile ?? Enumerable.Empty<string>()).Where(n => !string.Equals(n, block, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                result.AddRange(XrefNormalize.Find(memory, other)?.DoorEdits ?? new List<XrefDoorEdit>());
            }

            return result;
        }

        /// <summary>
        /// Sửa cửa chờ ghi của mục xref KHÔNG còn block trong file tổng (người dùng gỡ xref / chuyển bản chèn sang tên block khác — ảnh 10/12 "xref không còn tồn tại trong file cad
        /// nhưng tool vẫn báo"): cùng FILE (<paramref name="keyOf"/>) với một block xref còn trong bản vẽ (<paramref name="live"/>: tên block → khóa file) → chuyển sang mục của block
        /// đó (sửa đã có của block đó giữ trước — cùng cửa thì không thêm); không còn block nào của file đó → để yên (không đếm, không ghi, không báo — gắn lại xref thì sửa về).
        /// true = có chuyển.
        /// </summary>
        public static bool AdoptOrphanEdits(XrefNormalizeSettings? settings, IReadOnlyDictionary<string, string>? live, Func<XrefNormalizeEntry, string> keyOf)
        {
            if (settings is null || live is null || keyOf is null)
            {
                return false;
            }

            bool changed = false;
            foreach (XrefNormalizeEntry orphan in settings.Entries.Where(e => e.DoorEdits.Count > 0 && !IsLive(live, e.Block)).ToList())
            {
                string key = keyOf(orphan);
                string? target = live.Where(p => p.Value == key).Select(p => p.Key).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                if (target is null)
                {
                    continue;
                }

                XrefNormalizeEntry destination = XrefNormalize.Ensure(settings, target, XrefNormalize.Find(settings, target)?.Path ?? orphan.Path);
                foreach (XrefDoorEdit edit in orphan.DoorEdits)
                {
                    if (!destination.DoorEdits.Any(d => d.OpeningId == edit.OpeningId && (edit.OpeningId.Length > 0 || d.TypeId == edit.TypeId)))
                    {
                        destination.DoorEdits.Add(edit);
                    }
                }

                orphan.DoorEdits.Clear();
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Số sửa cửa chờ ghi THẬT SỰ ghi được: của block xref còn trong bản vẽ, hoặc của mục đã gỡ nhưng cùng file với một block còn (<see cref="AdoptOrphanEdits"/> sẽ chuyển).
        /// Mục của xref đã gỡ hẳn không tính — nút Cập nhật xref không sáng vì nó.
        /// </summary>
        public static int Pending(XrefNormalizeSettings? settings, IReadOnlyDictionary<string, string>? live, Func<XrefNormalizeEntry, string> keyOf)
        {
            if (settings is null || live is null || keyOf is null)
            {
                return 0;
            }

            var keys = new HashSet<string>(live.Values);
            return settings.Entries.Where(e => e.DoorEdits.Count > 0 && (IsLive(live, e.Block) || keys.Contains(keyOf(e)))).Sum(e => e.DoorEdits.Count);
        }

        private static bool IsLive(IReadOnlyDictionary<string, string> live, string block) =>
            live.Keys.Any(k => string.Equals(k, block, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Bản chép tường của xref đặt vào file tổng: đường vẽ theo <paramref name="map"/> (xref → file tổng), tầng = <paramref name="levelId"/> (rỗng = giữ tầng trong xref), mã
        /// tường + mã ô cửa thêm <paramref name="suffix"/>. Tường gốc không đổi. Mẫu cửa quét từ bản vẽ (nét / hatch toạ độ riêng của cửa, không đổi khi đặt) DÙNG CHUNG với tường
        /// gốc, không chép (11/12: file 38 bản chèn xref, 2/3 dữ liệu là mẫu cửa — chép JSON mỗi lần bấm cửa mất ~0,5 s).
        /// </summary>
        public static Wall Place(Wall wall, Func<Vector2, Vector2> map, bool mirrored, string? levelId, string? suffix)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            Wall copy = CopyKeepingSamples(wall);
            WallTransform.Apply(copy, map, mirrored);
            if (!string.IsNullOrEmpty(levelId))
            {
                copy.LevelId = levelId!;
            }

            if (!string.IsNullOrEmpty(suffix))
            {
                copy.Id += suffix;
                foreach (WallOpening opening in copy.Openings)
                {
                    opening.Id += suffix;
                }
            }

            return copy;
        }

        /// <summary>Bản chép JSON của tường, mẫu cửa (<see cref="OpeningStyle.Samples"/>) gắn lại chính các đối tượng mẫu của bản gốc (danh sách riêng) thay vì chép.</summary>
        public static Wall CopyKeepingSamples(Wall wall)
        {
            var saved = new List<(string Id, OpeningStyle Style, List<DoorSample> Samples)>();
            foreach (WallOpening opening in wall.Openings ?? new List<WallOpening>())
            {
                if (opening?.Style?.Samples is List<DoorSample> samples && samples.Count > 0)
                {
                    saved.Add((opening.Id ?? string.Empty, opening.Style, samples));
                    opening.Style.Samples = new List<DoorSample>();
                }
            }

            string json;
            try
            {
                json = JsonCodec.Serialize(wall);
            }
            finally
            {
                saved.ForEach(x => x.Style.Samples = x.Samples);
            }

            Wall copy = JsonCodec.Deserialize<Wall>(json);
            foreach ((string id, OpeningStyle _, List<DoorSample> samples) in saved)
            {
                if (copy.Openings.FirstOrDefault(o => o?.Style != null && (o.Id ?? string.Empty) == id && o.Style.Samples.Count == 0) is WallOpening target)
                {
                    target.Style.Samples = new List<DoorSample>(samples);
                }
            }

            return copy;
        }

        /// <summary>Khối cột / dầm / sàn của xref đặt vào file tổng (mã nguồn thêm <paramref name="suffix"/>).</summary>
        public static SectionSolid Place(SectionSolid solid, Func<Vector2, Vector2> map, string? suffix)
        {
            if (solid is null)
            {
                throw new ArgumentNullException(nameof(solid));
            }

            SectionSolid placed = solid.Map(map);
            if (!string.IsNullOrEmpty(suffix) && placed.SourceId.Length > 0)
            {
                placed.SourceId += suffix;
            }

            return placed;
        }

        /// <summary>
        /// Tầng ở file tổng cho cấu kiện của xref CHƯA nhớ tầng (03/12 — file tổng mới: mã tầng trong xref khác mã tầng của file tổng → không dò được phòng, phải mở tab xref mới
        /// nhận). Mã tầng trong xref → tầng file tổng: cùng mã → cùng tên (bỏ hoa thường, khoảng trắng) → cùng cao độ (±1 mm); file tổng chỉ có MỘT tầng → tầng đó. Không khớp
        /// → rỗng (cấu kiện coi như mọi tầng). File tổng chưa lưu tầng nào (dùng tầng tạm "Tầng 1") hoặc tường mang mã tầng không có trong dự án của xref (xref chuẩn hóa từ
        /// file tổng khác — file thử KIMTON 03/12) → cũng rỗng: mã tầng không đáng tin thì không lọc.
        /// </summary>
        public static Func<string, string> LevelMap(IEnumerable<BuildingLevel>? xrefLevels, IEnumerable<BuildingLevel>? masterLevels)
        {
            List<BuildingLevel> master = (masterLevels ?? Enumerable.Empty<BuildingLevel>()).Where(l => l != null).ToList();
            List<BuildingLevel> own = (xrefLevels ?? Enumerable.Empty<BuildingLevel>()).Where(l => l != null).ToList();
            static string Name(string? name) => string.Join(" ", (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
            return levelId =>
            {
                if (master.Count == 0)
                {
                    return string.Empty;
                }

                if (string.IsNullOrEmpty(levelId) || master.Any(l => l.Id == levelId))
                {
                    return levelId ?? string.Empty;
                }

                BuildingLevel? source = own.FirstOrDefault(l => l.Id == levelId);
                BuildingLevel? found = source is null ? null
                    : master.FirstOrDefault(l => Name(l.Name).Length > 0 && Name(l.Name) == Name(source.Name))
                      ?? master.FirstOrDefault(l => Math.Abs(l.Elevation - source.Elevation) <= 1);
                return found?.Id ?? (master.Count == 1 ? master[0].Id : string.Empty);
            };
        }

        /// <summary>
        /// Tầng đã nhớ của xref (câu 7) còn dùng được: chỉ khi file tổng còn tầng đó. Mã nhớ lỗi thời (file tổng chưa lưu tầng, tầng đã xóa / thay khi nhận bộ dữ liệu chung, nhớ từ
        /// file tổng khác — 03/12 lượt 3, "khắc phục triệt để") → rỗng: tầng cấu kiện xref tự suy theo <see cref="LevelMap"/>, không lọc mất cả xref.
        /// </summary>
        public static string RememberedLevel(string? remembered, IEnumerable<BuildingLevel>? masterLevels) =>
            !string.IsNullOrEmpty(remembered) && (masterLevels ?? Enumerable.Empty<BuildingLevel>()).Any(l => l != null && l.Id == remembered) ? remembered! : string.Empty;

        /// <summary>
        /// Xref có cấu kiện cho phòng: tường cùng tầng với phòng chạm vùng quanh phòng (<paramref name="min"/>–<paramref name="max"/>). Dùng chọn bản chèn xref nào vào mặt
        /// bằng triển khai.
        /// </summary>
        public static bool Serves(IEnumerable<Wall> walls, string? roomLevelId, Vector2 min, Vector2 max) =>
            (walls ?? Enumerable.Empty<Wall>()).Any(w => (string.IsNullOrEmpty(roomLevelId) || string.IsNullOrEmpty(w.LevelId) || w.LevelId == roomLevelId)
                && Polyline2.TouchesBox(w.Points, w.Closed, min, max));
    }
}
