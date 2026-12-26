using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Interop
{
    /// <summary>Một đối tượng đọc được từ bản vẽ: hiện trạng + vân tay đã lưu trên nó (null = không có — chưa từng do tool ghi).</summary>
    public sealed class ScannedObject
    {
        public ScannedObject(BimFingerprint actual, BimFingerprint? stored)
        {
            Actual = actual ?? throw new ArgumentNullException(nameof(actual));
            Stored = stored;
        }

        public BimFingerprint Actual { get; }

        public BimFingerprint? Stored { get; }

        public string BimId => Stored?.BimId ?? string.Empty;

        /// <summary>Bản gốc (handle khớp vân tay) — không phải bản do COPY / dán tạo ra.</summary>
        public bool IsOriginal => Stored != null && Stored.Handle == Actual.Handle;
    }

    /// <summary>Loại thay đổi của một đối tượng.</summary>
    public static class ChangeTypes
    {
        public const string Modified = "modified";
        public const string Copied = "copied";
        public const string Deleted = "deleted";
        public const string Added = "added";
    }

    /// <summary>Tên trường so sánh (thuộc tính / tham số động có tiền tố + tên).</summary>
    public static class ChangeFields
    {
        public const string Position = "position";
        public const string Rotation = "rotation";
        public const string Mirror = "mirror";
        public const string Scale = "scale";
        public const string Layer = "layer";
        public const string Block = "block";
        public const string Geometry = "geometry";
        public const string AttributePrefix = "attr:";
        public const string DynamicPrefix = "dyn:";
    }

    /// <summary>Kết quả áp một thay đổi (bảng thay đổi, nhật ký).</summary>
    public static class ApplyStatuses
    {
        /// <summary>Chưa áp.</summary>
        public const string Pending = "";
        public const string Applied = "applied";

        /// <summary>Đã áp phần hỗ trợ, bỏ qua vài trường (xem thông báo).</summary>
        public const string Partial = "partial";

        /// <summary>Không áp vì xung đột.</summary>
        public const string Skipped = "skipped";
        public const string Error = "error";

        /// <summary>Chưa có bộ áp cho loại / kiểu thay đổi này.</summary>
        public const string Unsupported = "unsupported";

        public static string DisplayName(string? status)
        {
            switch (status)
            {
                case Applied:
                    return "Đã áp";
                case Partial:
                    return "Đã áp một phần";
                case Skipped:
                    return "Không áp (xung đột)";
                case Error:
                    return "Lỗi — đã hoàn tác";
                case Unsupported:
                    return "Chưa hỗ trợ";
                default:
                    return string.Empty;
            }
        }

        public static bool IsDone(string? status) => status == Applied || status == Partial;
    }

    /// <summary>Một trường đổi: trước (gốc lúc gửi) → sau (đối tác); <see cref="Mine"/> = giá trị trong file đang mở.</summary>
    public sealed class FieldChange
    {
        public string Field { get; set; } = string.Empty;

        /// <summary>Tên hiển thị tiếng Việt, vd. "Vị trí", "Chữ KICHTHUOC".</summary>
        public string Label { get; set; } = string.Empty;

        public string Before { get; set; } = string.Empty;

        public string After { get; set; } = string.Empty;

        public string Mine { get; set; } = string.Empty;

        /// <summary>File đang mở cũng đã đổi trường này sau khi gửi → không tự áp.</summary>
        public bool Conflict { get; set; }

        public string Text => $"{Label}: {Before} → {After}";
    }

    /// <summary>Thay đổi của MỘT đối tượng trong file đối tác so với lúc gửi (một dòng của bảng thay đổi).</summary>
    public sealed class PartnerChange
    {
        public string BimId { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;

        public string ChangeType { get; set; } = ChangeTypes.Modified;

        public string Block { get; set; } = string.Empty;

        /// <summary>Handle trong file đối tác (0 = không còn — đã xóa).</summary>
        public long TheirHandle { get; set; }

        /// <summary>Handle trong file đang mở (0 = không có).</summary>
        public long MyHandle { get; set; }

        /// <summary>Lưu ý cho người dùng (không chặn áp) — vd. file đối tác đã được TP-Arch ghi lại nên so thẳng với file của bạn.</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>
        /// "Quét file đang mở": <see cref="TheirHandle"/> nằm NGAY trong bản vẽ đang mở (bản sao của đối tác ở đó) — áp xong bộ chạy xóa bản sao
        /// đó (bộ áp đã vẽ lại đối tượng chuẩn).
        /// </summary>
        public bool InOpenFile { get; set; }

        public List<FieldChange> Fields { get; } = new List<FieldChange>();

        public bool Conflict { get; set; }

        public string ConflictReason { get; set; } = string.Empty;

        public bool CanApply => !Conflict;

        /// <summary>Hiện trạng trong file đối tác (null = đã xóa).</summary>
        public BimFingerprint? Theirs { get; set; }

        /// <summary>Vân tay GỐC (lúc tool ghi, trước khi gửi) — bộ áp cần để biết xoay / lật so với lúc vẽ.</summary>
        public BimFingerprint? Base { get; set; }

        /// <summary>File đối tác chứa thay đổi này.</summary>
        public string SourceFile { get; set; } = string.Empty;

        /// <summary>Kết quả áp (<see cref="ApplyStatuses"/>).</summary>
        public string ApplyStatus { get; set; } = ApplyStatuses.Pending;

        public string ApplyMessage { get; set; } = string.Empty;

        /// <summary>
        /// Dữ liệu riêng của bộ quét thêm (<c>IPartnerChangeSource</c>) cho bộ áp cùng loại — vd. tường trước / sau khi hiểu vùng gộp bị sửa (JSON
        /// <c>WallRegionPatch</c>, W4b). Rỗng với dòng so vân tay.
        /// </summary>
        public string Payload { get; set; } = string.Empty;

        /// <summary>Trường có tên <paramref name="field"/> (null nếu không đổi).</summary>
        public FieldChange? Field(string field) => Fields.FirstOrDefault(f => string.Equals(f.Field, field, StringComparison.OrdinalIgnoreCase));

        /// <summary>Mô tả ngắn tiếng Việt, vd. "Cửa D1 — Dời 350 mm; Chữ KICHTHUOC: 900x2200 → 1000x2200".</summary>
        public string Summary
        {
            get
            {
                string head = BimKinds.DisplayName(Kind) + (string.IsNullOrEmpty(Block) ? string.Empty : " (" + Block + ")");
                switch (ChangeType)
                {
                    case ChangeTypes.Copied:
                        return head + " — bản sao mới";
                    case ChangeTypes.Deleted:
                        return head + " — đã xóa (hoặc EXPLODE)";
                    case ChangeTypes.Added:
                        return head + " — thêm mới, chưa có dữ liệu BIM (áp = nhận nuôi thành đối tượng của tool)";
                    default:
                        return head + " — " + string.Join("; ", Fields.Select(f => f.Text));
                }
            }
        }
    }

    /// <summary>
    /// So 3 chiều (spec interop "Đọc lại thay đổi", Q4): GỐC = vân tay lưu trong file đối tác (lúc tool ghi, trước khi gửi), ĐỐI TÁC = hiện
    /// trạng file đó, CỦA TÔI = file đang mở. Đối tác đổi trường mà file của tôi KHÔNG đổi → áp được; cả hai cùng đổi, hoặc file của tôi đã
    /// xóa đối tượng → xung đột (cảnh báo, không tự áp). Thuần — test <c>ChangeScannerTests</c>.
    /// </summary>
    public static class ChangeScanner
    {
        /// <summary>Dời dưới mức này (mm) coi như không dời.</summary>
        public const double PositionTolerance = 0.5;

        /// <summary>Xoay dưới mức này (radian) coi như không xoay.</summary>
        public const double AngleTolerance = 1e-4;

        /// <param name="theirs">Mọi đối tượng cấp ngoài cùng đáng quan tâm trong file đối tác (có vân tay, hoặc block nhận ra được).</param>
        /// <param name="baseIndex">Mục lục trong file đối tác (danh sách lúc gửi); rỗng = không phát hiện được đối tượng bị xóa.</param>
        /// <param name="mine">Các đối tượng có vân tay trong file đang mở.</param>
        /// <param name="detectPartnerTool">
        /// Nhận ra đối tác cũng dùng TP-Arch (so thẳng với file của bạn). Tắt khi "quét file đang mở" (hai phía là cùng một file — vân tay mới
        /// hơn mục lục chỉ là bạn sửa trong phiên).
        /// </param>
        public static List<PartnerChange> Compare(IEnumerable<ScannedObject> theirs, IEnumerable<BimFingerprint> baseIndex, IEnumerable<ScannedObject> mine,
            bool detectPartnerTool = true)
        {
            List<ScannedObject> theirList = (theirs ?? Array.Empty<ScannedObject>()).Where(o => o != null).ToList();
            Dictionary<string, ScannedObject> myObjects = Originals(mine);
            var result = new List<PartnerChange>();

            // Bản gốc mất mà còn ĐÚNG MỘT bản sao (MIRROR có xóa bản gốc, cắt + dán) → coi bản sao là bản gốc bị dời / lật.
            var originals = new HashSet<string>(theirList.Where(o => o.IsOriginal).Select(o => o.BimId), StringComparer.Ordinal);
            var standIns = new HashSet<ScannedObject>(theirList
                .Where(o => o.Stored != null && !o.IsOriginal && !originals.Contains(o.BimId))
                .GroupBy(o => o.BimId, StringComparer.Ordinal)
                .Where(g => g.Count() == 1)
                .Select(g => g.First()));

            // Đối tác cũng có TP-Arch: tool bên đó vẽ lại → đóng vân tay MỚI (gốc lúc gửi mất, mục lục ghi lại khi lưu). Nhận ra khi một đối
            // tượng chung có vân tay bên đối tác MỚI hơn bên bạn (không có TP-Arch thì đối tác không tạo được vân tay mới).
            var shared = theirList.Where(o => o.IsOriginal && myObjects.ContainsKey(o.BimId)).ToList();
            bool partnerUsedTool = detectPartnerTool && shared.Any(o => IsLater(o.Stored!.WrittenAt, myObjects[o.BimId].Stored!.WrittenAt));

            // Mốc "lúc gửi": vân tay mới nhất mà HAI bên còn giống hệt (chưa ai ghi lại sau khi gửi).
            string sentMark = shared
                .Where(o => string.Equals(o.Stored!.WrittenAt, myObjects[o.BimId].Stored!.WrittenAt, StringComparison.Ordinal))
                .Select(o => o.Stored!.WrittenAt)
                .Where(w => w.Length > 0)
                .OrderByDescending(w => w, StringComparer.Ordinal)
                .FirstOrDefault() ?? string.Empty;
            const string toolNote = "File đối tác đã được TP-Arch ghi lại — so thẳng với file của bạn.";

            foreach (ScannedObject their in theirList)
            {
                if (their.Stored is null)
                {
                    result.Add(new PartnerChange
                    {
                        Kind = their.Actual.Kind,
                        ChangeType = ChangeTypes.Added,
                        Block = their.Actual.Block,
                        TheirHandle = their.Actual.Handle,
                        Theirs = their.Actual,
                    });
                    continue;
                }

                myObjects.TryGetValue(their.BimId, out ScannedObject? my);
                if (!their.IsOriginal && !standIns.Contains(their))
                {
                    result.Add(new PartnerChange
                    {
                        BimId = their.BimId,
                        Kind = their.Stored.Kind,
                        ChangeType = ChangeTypes.Copied,
                        Block = their.Actual.Block,
                        TheirHandle = their.Actual.Handle,
                        MyHandle = my?.Actual.Handle ?? 0,
                        Theirs = their.Actual,
                        Base = their.Stored,
                    });
                    continue;
                }

                // GỐC = vân tay CŨ hơn trong hai bên. Bên đối tác mới hơn = tool bên đó đã vẽ lại → gốc là vân tay bên bạn (đối tượng sinh từ
                // mô hình như tag thì bỏ qua: tool vẽ lại theo mô hình, không phải đối tác sửa tay).
                BimFingerprint baseline = their.Stored;
                bool viaTool = partnerUsedTool && my?.Stored != null && !BimKinds.IsDerived(their.Stored.Kind)
                    && IsLater(their.Stored.WrittenAt, my.Stored.WrittenAt);
                if (viaTool)
                {
                    baseline = my!.Stored!;
                }

                if (my is null && partnerUsedTool && !BimKinds.IsDerived(their.Stored.Kind) && IsLater(their.Stored.WrittenAt, sentMark))
                {
                    // Không có bên bạn + ghi sau lúc gửi → đối tác thêm bằng TP-Arch.
                    result.Add(new PartnerChange
                    {
                        BimId = their.BimId,
                        Kind = their.Stored.Kind,
                        ChangeType = ChangeTypes.Added,
                        Block = their.Actual.Block,
                        TheirHandle = their.Actual.Handle,
                        Theirs = their.Actual,
                        Note = "Đối tác thêm bằng TP-Arch.",
                    });
                    continue;
                }

                List<FieldChange> fields = Diff(baseline, their.Actual);
                if (fields.Count == 0)
                {
                    continue;
                }

                var change = new PartnerChange
                {
                    BimId = their.BimId,
                    Kind = their.Stored.Kind,
                    Block = their.Actual.Block,
                    TheirHandle = their.Actual.Handle,
                    MyHandle = my?.Actual.Handle ?? 0,
                    Theirs = their.Actual,
                    Base = baseline,
                    Note = viaTool ? toolNote : string.Empty,
                };
                change.Fields.AddRange(fields);
                if (my is null)
                {
                    change.Conflict = true;
                    change.ConflictReason = "Đối tượng không còn trong file của bạn (đã xóa hoặc vẽ lại khác mã).";
                }
                else
                {
                    // Trường file của tôi cũng đã đổi so với GỐC → hai bên cùng sửa.
                    Dictionary<string, FieldChange> mineChanged = Diff(baseline, my.Actual).ToDictionary(f => f.Field, StringComparer.OrdinalIgnoreCase);
                    foreach (FieldChange field in change.Fields)
                    {
                        if (mineChanged.TryGetValue(field.Field, out FieldChange? mineField))
                        {
                            field.Mine = mineField.After;
                            field.Conflict = !string.Equals(mineField.After, field.After, StringComparison.Ordinal);
                        }
                        else
                        {
                            field.Mine = field.Before;
                        }
                    }

                    List<FieldChange> clashes = change.Fields.Where(f => f.Conflict).ToList();
                    if (clashes.Count > 0)
                    {
                        change.Conflict = true;
                        change.ConflictReason = "Bạn cũng đã sửa sau khi gửi: " + string.Join(", ", clashes.Select(f => f.Label)) + ".";
                    }
                }

                result.Add(change);
            }

            // Bị xóa: có trong mục lục lúc gửi mà file đối tác không còn bản gốc.
            var present = new HashSet<string>(theirList.Where(o => o.IsOriginal || standIns.Contains(o)).Select(o => o.BimId), StringComparer.Ordinal);
            foreach (BimFingerprint item in (baseIndex ?? Array.Empty<BimFingerprint>()).Where(i => i != null && !string.IsNullOrEmpty(i.BimId)))
            {
                if (present.Contains(item.BimId) || !myObjects.TryGetValue(item.BimId, out ScannedObject? my))
                {
                    continue; // còn ở file đối tác, hoặc file của tôi cũng không còn
                }

                var change = new PartnerChange
                {
                    BimId = item.BimId,
                    Kind = item.Kind,
                    ChangeType = ChangeTypes.Deleted,
                    Block = item.Block,
                    MyHandle = my.Actual.Handle,
                    Base = item,
                };
                List<FieldChange> mineChanged = Diff(item, my.Actual);
                if (mineChanged.Count > 0)
                {
                    change.Conflict = true;
                    change.ConflictReason = "Đối tác xóa nhưng bạn đã sửa sau khi gửi: " + string.Join(", ", mineChanged.Select(f => f.Label)) + ".";
                }

                result.Add(change);
            }

            // Đối tác có TP-Arch: mục lục bên đó đã ghi lại khi lưu (mất thứ bị xóa) → so thẳng: có bên bạn, không còn bên đối tác.
            if (partnerUsedTool)
            {
                var listed = new HashSet<string>(result.Where(c => c.ChangeType == ChangeTypes.Deleted).Select(c => c.BimId), StringComparer.Ordinal);
                foreach (ScannedObject my in myObjects.Values)
                {
                    BimFingerprint stored = my.Stored!;
                    if (present.Contains(stored.BimId) || listed.Contains(stored.BimId) || BimKinds.IsDerived(stored.Kind))
                    {
                        continue;
                    }

                    var change = new PartnerChange
                    {
                        BimId = stored.BimId,
                        Kind = stored.Kind,
                        ChangeType = ChangeTypes.Deleted,
                        Block = stored.Block,
                        MyHandle = my.Actual.Handle,
                        Base = stored,
                        Note = toolNote,
                    };

                    // Ghi trước mốc lúc gửi → chắc chắn có trong file đã gửi → đối tác xóa. Ghi sau → có thể bạn thêm / vẽ lại sau khi gửi.
                    if (sentMark.Length == 0 || IsLater(stored.WrittenAt, sentMark))
                    {
                        change.Conflict = true;
                        change.ConflictReason = "Không có trong file đối tác — đối tác đã xóa, hoặc bạn thêm / vẽ lại sau khi gửi. Kiểm tra rồi tự xóa bằng tool nếu cần.";
                    }

                    result.Add(change);
                }
            }

            FollowParents(result);
            return result;
        }

        /// <summary>
        /// Đối tác dời / xoay / lật / copy cả tường KÈM cửa, tag: cửa / tag đi đúng theo phép biến đổi của một tường đổi cùng lúc → bỏ phần dời của
        /// chúng (áp tường là cửa đi theo, tag vẽ lại theo mô hình); không còn gì → bỏ dòng đó. Tránh dời hai lần.
        /// </summary>
        public static void FollowParents(List<PartnerChange> changes)
        {
            if (changes is null)
            {
                return;
            }

            var parents = changes
                .Where(c => c.Kind == BimKinds.Wall && c.Base != null && c.Theirs != null && !c.Conflict
                    && (c.ChangeType == ChangeTypes.Copied || c.Fields.Any(IsPose)))
                .Select(c => (c.ChangeType, Map: BimPose.Map(c.Base!, c.Theirs!), Mirrored: BimPose.MirrorChanged(c.Base!, c.Theirs!)))
                .ToList();
            if (parents.Count == 0)
            {
                return;
            }

            foreach (PartnerChange child in changes.Where(c => (c.Kind == BimKinds.Door || c.Kind == BimKinds.Tag) && c.Base != null && c.Theirs != null).ToList())
            {
                bool follows = parents.Any(p => (p.ChangeType == ChangeTypes.Copied) == (child.ChangeType == ChangeTypes.Copied)
                    && BimPose.FollowsMap(p.Map, p.Mirrored, child.Base!, child.Theirs!, 1.0));
                if (!follows)
                {
                    continue;
                }

                if (child.ChangeType == ChangeTypes.Copied)
                {
                    changes.Remove(child); // bản sao tường tự sinh cửa / tag
                    continue;
                }

                child.Fields.RemoveAll(IsPose);
                if (child.Fields.Count == 0)
                {
                    changes.Remove(child);
                }
                else
                {
                    if (child.Conflict && child.MyHandle != 0 && !child.Fields.Any(f => f.Conflict))
                    {
                        child.Conflict = false; // xung đột chỉ ở phần dời (đã bỏ)
                        child.ConflictReason = string.Empty;
                    }

                    child.Note = "Dời theo tường — chỉ áp phần sửa còn lại.";
                }
            }
        }

        private static bool IsPose(FieldChange field) =>
            field.Field == ChangeFields.Position || field.Field == ChangeFields.Rotation || field.Field == ChangeFields.Mirror;

        /// <summary>Thời điểm ghi <paramref name="a"/> sau <paramref name="b"/> (chuỗi ISO cùng định dạng; rỗng = không biết → false).</summary>
        private static bool IsLater(string? a, string? b) =>
            !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.CompareOrdinal(a, b) > 0;

        /// <summary>Các trường khác nhau giữa hai trạng thái (trước → sau).</summary>
        public static List<FieldChange> Diff(BimFingerprint before, BimFingerprint after)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            var result = new List<FieldChange>();
            double dx = after.X - before.X;
            double dy = after.Y - before.Y;
            double distance = Math.Sqrt((dx * dx) + (dy * dy));
            if (distance > PositionTolerance)
            {
                result.Add(new FieldChange
                {
                    Field = ChangeFields.Position,
                    Label = "Vị trí",
                    Before = Point(before.X, before.Y),
                    After = Point(after.X, after.Y) + $" (dời {Number(distance)} mm)",
                });
            }

            double turn = Math.IEEERemainder(after.Rotation - before.Rotation, 2 * Math.PI);
            if (Math.Abs(turn) > AngleTolerance)
            {
                result.Add(new FieldChange { Field = ChangeFields.Rotation, Label = "Góc xoay", Before = Degrees(before.Rotation), After = Degrees(after.Rotation) });
            }

            if (before.Mirrored != after.Mirrored)
            {
                result.Add(new FieldChange { Field = ChangeFields.Mirror, Label = "Lật", Before = before.Mirrored ? "có" : "không", After = after.Mirrored ? "có" : "không" });
            }

            if (Math.Abs(Math.Abs(after.ScaleX) - Math.Abs(before.ScaleX)) > 1e-6 || Math.Abs(Math.Abs(after.ScaleY) - Math.Abs(before.ScaleY)) > 1e-6)
            {
                result.Add(new FieldChange
                {
                    Field = ChangeFields.Scale,
                    Label = "Tỷ lệ",
                    Before = Number(Math.Abs(before.ScaleX)) + "×" + Number(Math.Abs(before.ScaleY)),
                    After = Number(Math.Abs(after.ScaleX)) + "×" + Number(Math.Abs(after.ScaleY)),
                });
            }

            AddText(result, ChangeFields.Layer, "Layer", before.Layer, after.Layer);
            if (!ToolBlockNames.Same(before.Block, after.Block)) // đổi mã dự án trong tên block (27/11) không phải sửa của đối tác
            {
                AddText(result, ChangeFields.Block, "Block", before.Block, after.Block);
            }
            if (!string.IsNullOrEmpty(before.Geometry) && !string.IsNullOrEmpty(after.Geometry))
            {
                AddText(result, ChangeFields.Geometry, "Hình", before.Geometry, after.Geometry);
            }

            AddMap(result, ChangeFields.AttributePrefix, "Chữ ", before.Attributes, after.Attributes);
            AddMap(result, ChangeFields.DynamicPrefix, "Tham số ", before.Dynamic, after.Dynamic);
            return result;
        }

        /// <summary>Theo mã BIM: bản gốc (handle khớp vân tay); không có bản gốc thì bản đầu tiên.</summary>
        private static Dictionary<string, ScannedObject> Originals(IEnumerable<ScannedObject> objects)
        {
            var result = new Dictionary<string, ScannedObject>(StringComparer.Ordinal);
            foreach (ScannedObject o in (objects ?? Array.Empty<ScannedObject>()).Where(o => o?.Stored != null && o.BimId.Length > 0))
            {
                if (!result.TryGetValue(o.BimId, out ScannedObject? existing) || (!existing.IsOriginal && o.IsOriginal))
                {
                    result[o.BimId] = o;
                }
            }

            return result;
        }

        private static void AddText(List<FieldChange> result, string field, string label, string? before, string? after)
        {
            if (!string.Equals(before ?? string.Empty, after ?? string.Empty, StringComparison.Ordinal))
            {
                result.Add(new FieldChange { Field = field, Label = label, Before = before ?? string.Empty, After = after ?? string.Empty });
            }
        }

        private static void AddMap(List<FieldChange> result, string prefix, string label, Dictionary<string, string>? before, Dictionary<string, string>? after)
        {
            Dictionary<string, string> old = AnyCase(before);
            Dictionary<string, string> now = AnyCase(after);
            string Value(Dictionary<string, string> map, string key) => map.TryGetValue(key, out string? value) ? value : string.Empty;
            foreach (string key in old.Keys.Concat(now.Keys.Where(k => !old.ContainsKey(k))).Where(k => Value(old, k) != Value(now, k)).OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(new FieldChange { Field = prefix + key.ToUpperInvariant(), Label = label + key, Before = Value(old, key), After = Value(now, key) });
            }
        }

        /// <summary>Tra khóa không phân biệt hoa thường; trùng khóa thì lấy cái đầu. Bảng thống kê có hàng trăm ô nên không dò từng khóa một.</summary>
        private static Dictionary<string, string> AnyCase(Dictionary<string, string>? map)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> pair in map ?? new Dictionary<string, string>())
            {
                if (!result.ContainsKey(pair.Key))
                {
                    result[pair.Key] = pair.Value ?? string.Empty;
                }
            }

            return result;
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static string Point(double x, double y) => Number(x) + ", " + Number(y);

        private static string Degrees(double radians) => Number(radians * 180 / Math.PI) + "°";
    }
}
