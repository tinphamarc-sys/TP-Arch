using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Bộ nhận nuôi của MỘT loại đối tượng (ADR-0011 I8b, spec interop "Ghi chú I8b"): biến thứ đối tác vẽ / chèn thêm bằng AutoCAD thường (block thư
    /// viện chưa có dữ liệu, nét trên layer tim tường) thành đối tượng BIM của tool. Module vẽ loại đó cài và đăng ký ở <c>Initialize</c>
    /// (<see cref="Adopters.Register"/>). Bộ quét đối tác + lệnh <c>TPA_ADOPT</c> (module Đối tác) gọi qua đây — module Đối tác không tham chiếu
    /// module khác. Có thể cài thêm <see cref="IPartnerApplierPreparation"/> để nạp block thư viện NGOÀI giao dịch.
    /// </summary>
    public interface IAdopter
    {
        /// <summary>Loại (<see cref="BimKinds"/>) — trùng loại của bộ áp.</summary>
        string Kind { get; }

        /// <summary>Tiền tố tên block nhận nuôi được (vd. <c>TPA_CUA_</c>).</summary>
        IEnumerable<string> BlockPrefixes { get; }

        /// <summary>Tên block nhận nuôi được (thư viện + bản vẽ của bạn <paramref name="mine"/>) — gọi một lần trước khi quét.</summary>
        IEnumerable<string> BlockNames(Transaction tr, Database mine);

        /// <summary>Layer có nét CAD (line / polyline thẳng) nhận nuôi được; rỗng = loại này không nhận nét.</summary>
        IEnumerable<string> CurveLayers(Transaction tr, Database mine);

        /// <summary>
        /// Nhận nuôi: <see cref="PartnerChange.Theirs"/> = hiện trạng (block: vân tay; nét: đường <see cref="CurvePath"/>). <see cref="PartnerChange.InOpenFile"/>
        /// + <see cref="PartnerChange.TheirHandle"/> = đối tượng nằm ngay trong file đang mở → thay bằng đối tượng BIM (xóa / gắn dữ liệu vào bản đó).
        /// Lỗi → trả <see cref="PartnerApplyResult.Error"/> (bộ chạy hoàn tác mục đó).
        /// </summary>
        PartnerApplyResult Adopt(Transaction tr, Database db, PartnerChange change);
    }

    /// <summary>Bảng tra "tên block / layer → loại nhận nuôi" dựng một lần từ mọi bộ nhận nuôi (<see cref="Adopters.Catalog"/>).</summary>
    public sealed class AdoptionCatalog
    {
        private readonly Dictionary<string, string> _blocks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string Prefix, string Kind)> _prefixes = new List<(string, string)>();
        private readonly Dictionary<string, string> _layers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal void AddBlock(string name, string kind)
        {
            if (!string.IsNullOrWhiteSpace(name) && !_blocks.ContainsKey(name.Trim()))
            {
                _blocks[name.Trim()] = kind;
            }
        }

        internal void AddPrefix(string prefix, string kind)
        {
            if (!string.IsNullOrEmpty(prefix))
            {
                _prefixes.Add((prefix, kind));
            }
        }

        internal void AddLayer(string layer, string kind)
        {
            if (!string.IsNullOrWhiteSpace(layer) && !_layers.ContainsKey(layer.Trim()))
            {
                _layers[layer.Trim()] = kind;
            }
        }

        public bool HasLayers => _layers.Count > 0;

        /// <summary>Loại nhận nuôi của block tên <paramref name="name"/>; null = không nhận ra.</summary>
        public string? KindOfBlock(string? name)
        {
            string key = (name ?? string.Empty).Trim();
            if (key.Length == 0)
            {
                return null;
            }

            if (_blocks.TryGetValue(key, out string? kind) || _blocks.TryGetValue(ToolBlockNames.Canonical(key), out kind))
            {
                return kind; // block thư viện mang mã dự án (27/11) → tra theo tên gốc
            }

            string canonical = ToolBlockNames.Canonical(key);
            return _prefixes.FirstOrDefault(p => canonical.StartsWith(p.Prefix, StringComparison.OrdinalIgnoreCase)).Kind;
        }

        public string? KindOfLayer(string? layer) =>
            layer != null && _layers.TryGetValue(layer.Trim(), out string? kind) ? kind : null;
    }

    /// <summary>Danh bạ bộ nhận nuôi + quét nét CAD (ADR-0011 I8b). Chạy được trên bản vẽ phụ (file đối tác đọc bằng ReadDwgFile).</summary>
    public static class Adopters
    {
        private static readonly List<IAdopter> Registered = new List<IAdopter>();

        public static void Register(IAdopter adopter)
        {
            if (adopter is null)
            {
                throw new ArgumentNullException(nameof(adopter));
            }

            lock (Registered)
            {
                Registered.RemoveAll(a => string.Equals(a.Kind, adopter.Kind, StringComparison.Ordinal));
                Registered.Add(adopter);
            }
        }

        public static IAdopter? Find(string? kind)
        {
            lock (Registered)
            {
                return Registered.FirstOrDefault(a => string.Equals(a.Kind, kind, StringComparison.Ordinal));
            }
        }

        /// <summary>Bảng tra tên block / layer nhận nuôi được, theo thư viện + bản vẽ của bạn. Bộ nhận nuôi lỗi → bỏ qua bộ đó.</summary>
        public static AdoptionCatalog Catalog(Transaction tr, Database mine)
        {
            List<IAdopter> adopters;
            lock (Registered)
            {
                adopters = Registered.ToList();
            }

            var catalog = new AdoptionCatalog();
            foreach (IAdopter adopter in adopters)
            {
                try
                {
                    foreach (string prefix in adopter.BlockPrefixes ?? Enumerable.Empty<string>())
                    {
                        catalog.AddPrefix(prefix, adopter.Kind);
                    }

                    foreach (string name in adopter.BlockNames(tr, mine) ?? Enumerable.Empty<string>())
                    {
                        catalog.AddBlock(name, adopter.Kind);
                    }

                    foreach (string layer in adopter.CurveLayers(tr, mine) ?? Enumerable.Empty<string>())
                    {
                        catalog.AddLayer(layer, adopter.Kind);
                    }
                }
                catch (Exception)
                {
                    // Thư viện / bản vẽ không đọc được: bỏ qua loại này.
                }
            }

            return catalog;
        }

        /// <summary>
        /// Hiện trạng một đối tượng CHƯA có dữ liệu tool mà danh bạ nhận ra (block thư viện, nét trên layer nhận nuôi); null = không nhận nuôi được
        /// (đã là đối tượng của tool, hoặc không nhận ra).
        /// </summary>
        public static BimFingerprint? Capture(Transaction tr, DBObject obj, AdoptionCatalog catalog)
        {
            if (obj is null || catalog is null || !(obj is Entity entity) || IsToolObject(tr, entity) || Grids.GridAxisCarrier.Is(entity) || Grids.GridAxisCarrier.IsLeader(entity))
            {
                return null; // nét trục / đường gãy (Polyline 27/11) trên layer tim tường không phải nét tim tường để nhận nuôi
            }

            if (entity is BlockReference reference)
            {
                if (reference is Table || Sections.SectionEntities.IsBody(reference))
                {
                    return null; // thân của cửa vẽ trên mặt cắt / mặt đứng: đã là của tool
                }

                string? kind = catalog.KindOfBlock(Fingerprints.EffectiveName(tr, reference));
                return kind is null ? null : Fingerprints.Capture(tr, reference, string.Empty, kind);
            }

            string? lineKind = catalog.KindOfLayer(entity.Layer);
            if (lineKind is null || !TryGetPath(entity, out List<Vector2> points, out bool closed))
            {
                return null;
            }

            var fingerprint = new BimFingerprint
            {
                Kind = lineKind,
                Handle = entity.Handle.Value,
                Block = entity is Line ? "LINE" : "POLYLINE",
                Layer = entity.Layer,
            };
            CurvePath.Write(fingerprint, points, closed);
            return fingerprint;
        }

        /// <summary>Nét CAD nhận nuôi được trong Model (block đã có <see cref="Fingerprints.ScanModel"/> lo) — làm "hiện trạng" chưa có vân tay.</summary>
        public static List<ScannedObject> ScanCurves(Transaction tr, Database db, AdoptionCatalog catalog)
        {
            var result = new List<ScannedObject>();
            if (catalog is null || !catalog.HasLayers)
            {
                return result;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Curve curve) || curve is BlockReference || Fingerprints.IsDeployRepresentation(curve))
                {
                    continue;
                }

                if (Capture(tr, curve, catalog) is BimFingerprint fingerprint)
                {
                    result.Add(new ScannedObject(fingerprint, null));
                }
            }

            return result;
        }

        /// <summary>Line / polyline thẳng (không cung) → các điểm; polyline có cung / loại khác → false.</summary>
        public static bool TryGetPath(Entity entity, out List<Vector2> points, out bool closed)
        {
            points = new List<Vector2>();
            closed = false;
            switch (entity)
            {
                case Line line:
                    points.Add(new Vector2(line.StartPoint.X, line.StartPoint.Y));
                    points.Add(new Vector2(line.EndPoint.X, line.EndPoint.Y));
                    return line.Length > Tolerance.Length;
                case Polyline polyline:
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                        {
                            points.Clear();
                            return false; // cung tròn: tường cong chưa hỗ trợ
                        }

                        var p = polyline.GetPoint2dAt(i);
                        points.Add(new Vector2(p.X, p.Y));
                    }

                    closed = polyline.Closed;
                    return points.Count >= 2;
                default:
                    return false;
            }
        }

        /// <summary>Đối tượng đã mang dữ liệu / vân tay của tool (không phải thứ cần nhận nuôi).</summary>
        private static bool IsToolObject(Transaction tr, Entity entity) =>
            !entity.ExtensionDictionary.IsNull && (EnvelopeStore.Read(tr, entity) != null || Fingerprints.Read(tr, entity) != null);
    }
}
