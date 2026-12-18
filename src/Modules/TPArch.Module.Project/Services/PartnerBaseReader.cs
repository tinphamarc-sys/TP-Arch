using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>Thiết lập nền đối tác của bản vẽ (NOD <see cref="PartnerBaseStorage.Key"/>); chưa có / hỏng → mặc định (chưa chỉ layer).</summary>
    internal static class PartnerBaseStore
    {
        public static PartnerBaseSettings Read(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, PartnerBaseStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, PartnerBaseStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    return PartnerBaseStorage.Serializer.Unwrap(envelope);
                }
                catch (System.Exception)
                {
                    // Bản mới hơn / hỏng: hỏi lại layer.
                }
            }

            return new PartnerBaseSettings();
        }

        public static void Write(Transaction tr, Database db, PartnerBaseSettings settings)
        {
            if (settings.HasLayers)
            {
                PartnerOpeningCodes.Assign(settings, PartnerRooms.OpeningWidths(PartnerBaseReader.Scan(tr, db, settings).Outline)); // mã theo bề rộng (30/11) — lưu cùng thiết lập
            }

            EnvelopeStore.WriteNamed(tr, db, PartnerBaseStorage.Key, PartnerBaseStorage.Serializer.Wrap(settings));
        }
    }

    /// <summary>
    /// Đọc nét của đối tác (spec partner-base, 27/11): duyệt Model + mọi block lồng (toạ độ thật qua biến đổi block), layer hiệu dụng (nét layer "0" trong block lấy layer
    /// và trạng thái ẩn của bản chèn, như AutoCAD). Gom mặt tường / cột / ô cửa để dò phòng + dấu nội dung từng nét (theo vùng), hoặc chép nét thành block nền (đổi layer
    /// chuẩn theo vai trò — câu 7). Bỏ qua đối tượng của tool ở MỌI cấp (dữ liệu / thẻ XData / block tool), chữ, kích thước, trục, layer tắt / đóng băng. KHÔNG sửa nét đối tác.
    /// Kết quả quét đọc một lần mỗi giao dịch (một lần ⟳ đọc nhiều bộ).
    /// </summary>
    internal sealed class PartnerBaseReader
    {
        /// <summary>Tên gốc block nền (mang mã dự án như mọi block tool).</summary>
        public const string BlockName = "TPA_TK_NEN_DOI_TAC";

        /// <summary>Block đồ đạc của nền đối tác (C1a — tách khỏi block tường + cửa).</summary>
        public const string FurnitureBlockName = "TPA_TK_NEN_VATDUNG";

        private const int MaxDepth = 12;

        /// <summary>Layer trục / kích thước của đối tác — không chép (tool tự dim, vẽ trục theo chuẩn). Không áp cho layer người dùng đã chỉ.</summary>
        private static readonly Regex SkipLayer = new Regex(@"grid|axis|truc|dim|kich\s*thuoc|defpoints", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly ConditionalWeakTable<Transaction, Dictionary<string, PartnerBaseReader>> Scans =
            new ConditionalWeakTable<Transaction, Dictionary<string, PartnerBaseReader>>();

        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly PartnerBaseSettings _settings;
        private readonly Dictionary<ObjectId, (string Name, bool Off, bool Frozen)> _layers = new Dictionary<ObjectId, (string, bool, bool)>();
        private readonly List<(string Key, Vector2 Min, Vector2 Max)> _leaves = new List<(string, Vector2, Vector2)>();
        private readonly List<string> _toolApps = new List<string>();
        private BlockTableRecord? _target;

        /// <summary>Khi chép: block đồ đạc (nét vai trò đồ đạc) — tách khỏi block tường + cửa (C1a).</summary>
        private BlockTableRecord? _furnitureTarget;

        /// <summary>Khi chép (EnsureBlock): khóa các block cửa trên layer chưa chỉ mà khe tự khép đã nhận làm ô cửa → chép lên layer CỬA (28/11 — "sai layer cửa").</summary>
        private HashSet<string>? _autoOpenings;

        /// <summary>Khi chép: vết cột (toạ độ thật) — tô của đối tác trong cột bỏ, tool tô bê tông riêng (28/11).</summary>
        private List<List<Vector2>>? _columnFills;
        private Func<string, ObjectId>? _layerOf;

        /// <summary>Khi chép: khe ô cửa (một / hai mặt tường) theo khóa bản chèn cửa — chỉ có khi có mẫu MẶT BẰNG (spec walls/door-views.md).</summary>
        private Dictionary<string, List<Segment2>>? _planGaps;

        private readonly Dictionary<string, string> _doorClaims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private ProjectSettings? _standards;
        private double _viewScale = 100;

        private PartnerBaseReader(Transaction tr, Database db, PartnerBaseSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public PartnerOutline Outline { get; } = new PartnerOutline();

        /// <summary>Dấu nội dung cả nền (so để chép lại block nền).</summary>
        public string Hash => HashIn(null, null);

        /// <summary>Quét (đọc lại trong cùng giao dịch → dùng kết quả cũ): gom mặt tường / cột / ô cửa + dấu từng nét.</summary>
        public static PartnerBaseReader Scan(Transaction tr, Database db, PartnerBaseSettings settings)
        {
            Dictionary<string, PartnerBaseReader> cache = Scans.GetOrCreateValue(tr);
            string key = Signature(settings) + "|" + TPArch.Core.Persistence.JsonCodec.Serialize(settings.ManualOpenings);
            if (!cache.TryGetValue(key, out PartnerBaseReader? reader))
            {
                reader = new PartnerBaseReader(tr, db, settings);
                reader.Run();
                reader.Outline.Manual.AddRange(settings.ManualOpenings); // ô cửa bấm 2 mép (đợt 2b): vừa khép phòng, vừa là ô cửa
                cache[key] = reader;
            }

            return reader;
        }

        /// <summary>
        /// Dấu nội dung các nét chạm khung [<paramref name="min"/>, <paramref name="max"/>] (null = cả nền) — vào dấu nguồn bộ triển khai: đối tác sửa nét ở phòng khác
        /// không làm bộ này vẽ lại.
        /// </summary>
        public string HashIn(Vector2? min, Vector2? max)
        {
            var sb = new StringBuilder(Signature(_settings));
            foreach ((string key, Vector2 a, Vector2 b) in _leaves)
            {
                if (min is Vector2 lo && max is Vector2 hi && (b.X < lo.X || a.X > hi.X || b.Y < lo.Y || a.Y > hi.Y))
                {
                    continue;
                }

                sb.Append(key).Append(';');
            }

            return DeployFingerprint.Hash(sb.ToString());
        }

        /// <summary>
        /// Block nền (định nghĩa giữ toạ độ thật, gốc 0): chưa có hoặc nét đối tác đổi → chép lại nét đối tác vào block. Dấu chỉ ghi SAU khi chép xong (chép hỏng giữa chừng →
        /// lần sau chép lại). Trả id.
        /// </summary>
        public static ObjectId EnsureBlock(Transaction tr, Database db, PartnerBaseSettings settings, ProjectSettings standards) =>
            EnsureBlocks(tr, db, settings, standards).Walls;

        /// <summary>
        /// Hai block nền như block nhóm của mô hình (spec deploy-components C1a — người dùng 28/11 chọn "2 block như mô hình"): <see cref="BlockName"/> = tường + cột (hatch cột) + cửa;
        /// <see cref="FurnitureBlockName"/> = đồ đạc + nét còn lại. Chép cùng lúc, cùng dấu (nét đối tác đổi → chép lại cả hai).
        /// </summary>
        public static (ObjectId Walls, ObjectId Furniture) EnsureBlocks(Transaction tr, Database db, PartnerBaseSettings settings, ProjectSettings standards)
        {
            double viewScale = standards.DrawingScale > 0 ? standards.DrawingScale : 100;
            string stamp = "nen:" + Scan(tr, db, settings).Hash + "|cot:" + viewScale.ToString(CultureInfo.InvariantCulture) + "|tach2|chon1|dv4" + PlanSampleStamp(settings)
                + "|" + JsonCodec.Serialize(settings.OpeningTypes.Select(t => t.Sizes)); // chon1: nét cửa trong bản chép mang mã ô cửa (bấm chọn trên mặt bằng — 30/11); dv4: block MB ghi thông tin đọc ngược BEDIT
            ObjectId id = ToolBlocks.Find(tr, db, BlockName);
            ObjectId furnitureId = ToolBlocks.Find(tr, db, FurnitureBlockName);
            if (!id.IsNull && !furnitureId.IsNull && string.Equals(((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Comments, stamp, StringComparison.Ordinal))
            {
                return (id, furnitureId);
            }

            if (id.IsNull)
            {
                id = ToolBlocks.Create(tr, db, BlockName, string.Empty);
            }

            if (furnitureId.IsNull)
            {
                furnitureId = ToolBlocks.Create(tr, db, FurnitureBlockName, string.Empty);
            }

            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            var furniture = (BlockTableRecord)tr.GetObject(furnitureId, OpenMode.ForWrite);
            block.Comments = string.Empty;
            foreach (BlockTableRecord record in new[] { block, furniture })
            {
                foreach (ObjectId old in record.Cast<ObjectId>().ToList())
                {
                    tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                }
            }

            var layerIds = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            var copier = new PartnerBaseReader(tr, db, settings)
            {
                _autoOpenings = new HashSet<string>(PartnerRooms.AutoGaps(Scan(tr, db, settings).Outline).Where(g => g.Block != null).SelectMany(g => g.Covering).Select(OpeningKey),
                    StringComparer.Ordinal),
                _columnFills = Scan(tr, db, settings).Outline.Columns.Where(c => c != null && c.Count >= 3).Select(c => c.ToList()).ToList(),
                _target = block,
                _furnitureTarget = furniture,
                _layerOf = role => layerIds.TryGetValue(role, out ObjectId layer) ? layer
                    : layerIds[role] = SymbolTables.EnsureLayer(tr, db, standards.GetLayer(role)),
                _planGaps = DoorGaps(Scan(tr, db, settings).Outline),
                _standards = standards,
                _viewScale = viewScale,
            };
            SymbolTables.EnsureRegApp(tr, db, DeployTag.App); // thẻ mã ô cửa trên nét cửa của bản chép
            copier.Run();
            copier.FillColumns(standards, viewScale);
            block.Comments = stamp;
            return (id, furnitureId);
        }

        /// <summary>Dấu mẫu MẶT BẰNG của các kiểu / ô cửa (đổi mẫu → chép lại block nền); không có mẫu → rỗng (dấu như cũ).</summary>
        private static string PlanSampleStamp(PartnerBaseSettings settings)
        {
            var styles = settings.OpeningTypes.Select(t => (t.Block, t.Code, t.Style)).Where(x => x.Style?.Sample(DoorViewKind.Plan) != null).Select(x => x.Block + "|" + x.Code + "|" + JsonCodec.Serialize(x.Style))
                .Concat(settings.OpeningOverrides.Where(o => o.Style?.Sample(DoorViewKind.Plan) != null).Select(o => o.Key + "|" + JsonCodec.Serialize(o.Style))).ToList();
            return styles.Count == 0 ? string.Empty : "|mb:" + DeployFingerprint.Hash(string.Join(";", styles));
        }

        /// <summary>Khe ô cửa theo khóa bản chèn cửa (cả khe tự khép có block phủ) — mã ô cửa cho nét cửa trong bản chép + chỗ đặt mẫu mặt bằng.</summary>
        private static Dictionary<string, List<Segment2>> DoorGaps(PartnerOutline outline)
        {
            var result = new Dictionary<string, List<Segment2>>(StringComparer.Ordinal);
            void Add(PartnerOpening opening, Segment2 gap)
            {
                string key = OpeningKey(opening);
                if (!result.TryGetValue(key, out List<Segment2>? list))
                {
                    result[key] = list = new List<Segment2>();
                }

                list.Add(gap);
            }

            foreach ((Segment2 gap, PartnerOpening opening) in PartnerRooms.OpeningGaps(outline.Walls, outline.Openings))
            {
                Add(opening, gap);
            }

            foreach (PartnerAutoGap auto in PartnerRooms.AutoGaps(outline).Where(g => g.Block != null))
            {
                foreach (PartnerOpening covering in auto.Covering)
                {
                    Add(covering, auto.Gap);
                }
            }

            return result;
        }

        /// <summary>
        /// Lúc chép: bản chèn cửa của đối tác có kiểu (hoặc ô Riêng) mang mẫu MẶT BẰNG → chèn block <c>&lt;Mã&gt;_CUA_&lt;mã&gt;_MB</c> vào khe ô cửa (bản lề / hướng mở theo cung cửa
        /// đối tác) THAY nét cửa đối tác; true = đã thay. Nét gốc của đối tác KHÔNG đổi (câu 8: chỉ bản chép trong block nền).
        /// </summary>
        private bool PlanDoor(BlockReference reference, BlockTableRecord block, Matrix3d inner, Matrix3d outer)
        {
            if (_target is null || !(DoorGapsOf(reference, block, inner) is (string pattern, List<Segment2> gaps)))
            {
                return false;
            }

            PartnerOpeningType? type = _settings.OpeningTypes.FirstOrDefault(t => string.Equals(t.Block, pattern, StringComparison.OrdinalIgnoreCase));
            if (type is null || type.Kind == PartnerOpeningType.Skip)
            {
                return false;
            }

            OpeningStyle? style = _settings.OpeningOverrides.FirstOrDefault(o => gaps.Any(g => PartnerRooms.OpeningKey(g) == o.Key))?.Style ?? type.Style;
            if (!(style?.Sample(DoorViewKind.Plan) is DoorSample sample)
                || !(DoorSamples.PlanFrame(gaps, DoorSampleReader.Read(_tr, reference, outer)) is DoorPlanFrame frame))
            {
                return false;
            }

            List<DoorSampleShape> shapes = DoorSamples.PlanShapes(sample, frame, style.DepthPlacement);
            string marker = DeployFingerprint.Hash(JsonCodec.Serialize(shapes)) + "-" + Math.Round(_viewScale).ToString(CultureInfo.InvariantCulture);
            try
            {
                var info = new DoorBlockInfo
                {
                    View = DoorViewKind.Plan,
                    OpeningId = PartnerRooms.OpeningId(PartnerRooms.CanonicalKey(gaps), pattern, gaps.Max(g => g.Length)),
                    Width = frame.Width,
                    Shift = DoorSamples.PlanShift(DoorSamples.Fit(sample, frame.Width, 0), frame.Thickness, style.DepthPlacement, null),
                };
                ObjectId id = DoorBlockDefinitions.Ensure(_tr, _db, DoorSamples.BlockName(type.CodeFor(frame.Width), DoorViewKind.Plan, sample, frame.Width, 0), marker, _doorClaims,
                    info, record => FillPlanDoor(record, shapes));
                var insert = new BlockReference(new Point3d(frame.Origin.X, frame.Origin.Y, 0), id)
                {
                    Rotation = frame.X.Angle,
                    ScaleFactors = new Scale3d(1, frame.Mirrored ? -1 : 1, 1),
                };
                insert.LayerId = _layerOf!(LayerIds.Door);
                _tr.AppendTo(_target, insert);
                insert.SetByLayer();
                TagDoor(insert, pattern, gaps);
                return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false; // không dựng được block mẫu → chép nét cửa đối tác như cũ
            }
        }

        /// <summary>Mẫu block + khe ô cửa của một bản chèn cửa trong lúc chép (khớp theo khóa bản chèn như lúc dò); không phải ô cửa đã nhận → null.</summary>
        private (string Pattern, List<Segment2> Gaps)? DoorGapsOf(BlockReference reference, BlockTableRecord block, Matrix3d inner)
        {
            if (_planGaps is null || !(Box(block) is (Point3d min, Point3d _)))
            {
                return null;
            }

            string dynamic = DynamicName(reference);
            string pattern = dynamic.Length > 0 ? dynamic : block.Name;
            Vector2 corner = Flat(new Point3d(min.X, min.Y, 0).TransformBy(inner));
            string key = pattern + "|" + Math.Round(corner.X).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(corner.Y).ToString(CultureInfo.InvariantCulture);
            return _planGaps.TryGetValue(key, out List<Segment2>? gaps) && gaps.Count > 0 ? (pattern, gaps) : ((string, List<Segment2>)?)null;
        }

        /// <summary>
        /// Thẻ mã ô cửa (nguồn "opening", mã <see cref="PartnerRooms.OpeningId"/> theo khóa CHUNG + bề rộng) trên nét cửa của bản chép — bấm cửa trên mặt bằng phòng mở mini panel cửa
        /// (người dùng 30/11: "trích đoạn mặt bằng đang trong block tôi không thể bấm vào cửa").
        /// </summary>
        private static void TagDoor(Entity entity, string pattern, List<Segment2> gaps) =>
            DeployRepresentation.Write(entity, new DeployTag
            {
                Role = DeployLayers.Door,
                SourceKind = "opening",
                SourceId = PartnerRooms.OpeningId(PartnerRooms.CanonicalKey(gaps), pattern, gaps.Max(g => g.Length)),
            });

        /// <summary>Nội dung block mẫu mặt bằng: polyline (giữ cung) layer cửa / nét khuất, hatch theo vật liệu ⚙ Tiêu chuẩn (mật độ theo tỷ lệ bản vẽ).</summary>
        private void FillPlanDoor(BlockTableRecord record, List<DoorSampleShape> shapes)
        {
            foreach (DoorSampleShape shape in shapes.Where(x => x.IsHatch))
            {
                string pattern = shape.Pattern; // giữ mẫu / góc / mật độ như mẫu vẽ (ảnh 30/11), layer hatch theo ⚙
                if (string.IsNullOrWhiteSpace(pattern))
                {
                    continue;
                }

                List<IReadOnlyList<Vector2>> loops = shape.Points().Select(l => (IReadOnlyList<Vector2>)DoorSamples.Flatten(l, true)).Where(l => l.Count >= 3).ToList();
                try
                {
                    double scale = shape.Scale > 0 ? shape.Scale : HatchPatternCatalog.ScaleFor(_db, pattern, TPArch.Core.Hatching.HatchDensity.DefaultPaperSpacing, _viewScale, 1);
                    _tr.AppendHatch(record, loops, pattern, scale, _layerOf!(LayerIds.WallHatch), shape.Angle).SetByLayer();
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Mẫu hatch không có trên máy — chỉ nét.
                }
            }

            foreach (DoorSampleShape shape in shapes.Where(x => !x.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points().Where(l => l.Count >= 2))
                {
                    var polyline = new Polyline();
                    for (int i = 0; i < loop.Count; i++)
                    {
                        polyline.AddVertexAt(i, new Point2d(loop[i].Point.X, loop[i].Point.Y), loop[i].Bulge, 0, 0);
                    }

                    polyline.Closed = shape.Closed;
                    polyline.LayerId = _layerOf!(shape.Hidden ? LayerIds.Hidden : LayerIds.Door);
                    _tr.AppendTo(record, polyline);
                    polyline.SetByLayer();
                    if (shape.Hidden)
                    {
                        LayerLinetypeScales.Set(_tr, polyline, Math.Max(1, _viewScale * 0.5));
                    }
                }
            }
        }

        /// <summary>Layer hiệu dụng của đối tượng được bấm (nét layer "0" trong block → layer bản chèn chứa nó): đối tượng trong cùng trước, bản chèn ngoài cùng sau.</summary>
        public static string EffectiveLayer(Transaction tr, Entity picked, IEnumerable<ObjectId> containersInnerFirst)
        {
            if (!string.Equals(picked.Layer, "0", StringComparison.Ordinal))
            {
                return picked.Layer;
            }

            foreach (ObjectId container in containersInnerFirst)
            {
                if (tr.GetObject(container, OpenMode.ForRead) is Entity entity && !string.Equals(entity.Layer, "0", StringComparison.Ordinal))
                {
                    return entity.Layer;
                }
            }

            return picked.Layer;
        }

        private static string Signature(PartnerBaseSettings settings) =>
            string.Join(",", settings.WallLayers) + "|" + string.Join(",", settings.ColumnLayers) + "|" + string.Join(",", settings.OpeningLayers) + "|v2"; // v2 (28/11): cửa khe tự khép lên layer cửa, hatch tính lại vùng tô

        private void Run()
        {
            var apps = (RegAppTable)_tr.GetObject(_db.RegAppTableId, OpenMode.ForRead);
            foreach (ObjectId appId in apps)
            {
                string name = ((RegAppTableRecord)_tr.GetObject(appId, OpenMode.ForRead)).Name;
                if (name.StartsWith("TPA", StringComparison.OrdinalIgnoreCase))
                {
                    _toolApps.Add(name);
                }
            }

            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (_tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    Visit(entity, Matrix3d.Identity, "0", false, false, false, 0);
                }
            }
        }

        private void Visit(Entity entity, Matrix3d transform, string parentLayer, bool parentOff, bool parentFrozen, bool inOpening, int depth)
        {
            if (!entity.Visible || depth > MaxDepth || IsTool(entity))
            {
                return;
            }

            (string own, bool off, bool frozen) = LayerOf(entity.LayerId);
            bool onZero = string.Equals(own, "0", StringComparison.Ordinal);
            string layer = onZero ? parentLayer : own;
            bool hidden = onZero ? parentOff || parentFrozen : off || frozen; // nét layer "0" trong block theo bản chèn (như AutoCAD)
            frozen = onZero ? parentFrozen : frozen;
            if (entity is Table || (entity is BlockReference && Skipped(entity)))
            {
                return;
            }

            if (entity is BlockReference reference)
            {
                if (!frozen)
                {
                    VisitBlock(reference, transform, layer, onZero ? parentOff : off, frozen, inOpening, depth); // bản chèn trên layer TẮT: chỉ nét layer "0" bị ẩn
                }

                return;
            }

            bool chosen = PartnerBaseSettings.Contains(_settings.WallLayers, layer) || PartnerBaseSettings.Contains(_settings.ColumnLayers, layer)
                || PartnerBaseSettings.Contains(_settings.OpeningLayers, layer);
            if (hidden || Skipped(entity) || (!chosen && SkipLayer.IsMatch(Plain(layer))))
            {
                return;
            }

            bool door = inOpening || PartnerBaseSettings.Contains(_settings.OpeningLayers, layer);
            bool wall = !door && PartnerBaseSettings.Contains(_settings.WallLayers, layer);
            bool column = !door && !wall && PartnerBaseSettings.Contains(_settings.ColumnLayers, layer);
            if (_target != null)
            {
                if (entity is Hatch && _columnFills != null && InsideColumn(entity, transform))
                {
                    return; // tô cột của đối tác (thử 28/11: chép vào block nền nhưng không hiện) — tool tô bê tông riêng (FillColumns)
                }

                string role = door ? LayerIds.Door
                    : entity is Hatch ? LayerIds.WallHatch
                    : wall ? LayerIds.WallEdge
                    : column ? LayerIds.Column
                    : LayerIds.Furniture;
                Copy(entity, transform, role);
                return;
            }

            List<Vector2> points = entity is Curve curve ? Sample(curve).Select(p => Flat(p.TransformBy(transform))).ToList() : Extents(entity, transform);
            if (points.Count == 0)
            {
                return;
            }

            var key = new StringBuilder(entity.Handle.Value.ToString("X", CultureInfo.InvariantCulture)).Append('|').Append(layer).Append('|')
                .Append(entity.GetRXClass().Name);
            foreach (Vector2 p in points)
            {
                key.Append('|').Append(Round(p.X)).Append(',').Append(Round(p.Y));
            }

            _leaves.Add((key.ToString(), new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y))));
            if ((wall || column) && entity is Curve shape)
            {
                Collect(points, shape.Closed, column);
            }
        }

        private void VisitBlock(BlockReference reference, Matrix3d transform, string layer, bool off, bool frozen, bool inOpening, int depth)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.IsLayout || ToolBlockNames.IsTool(block.Name) || ToolBlockNames.IsTool(DynamicName(reference)))
            {
                return;
            }

            Matrix3d inner = transform * reference.BlockTransform;
            bool opening = !inOpening && (PartnerBaseSettings.Contains(_settings.OpeningLayers, layer) || IsAutoOpening(reference, block, inner));
            if (opening && _target != null && PlanDoor(reference, block, inner, transform))
            {
                return; // mẫu mặt bằng thay nét cửa đối tác trong bản chép (spec walls/door-views.md)
            }

            (string Pattern, List<Segment2> Gaps)? door = opening && _target != null ? DoorGapsOf(reference, block, inner) : null;
            (string, List<Segment2>)? outer = _door;
            if (door != null)
            {
                _door = door; // nét con của bản chèn cửa mang mã ô cửa
            }

            bool candidate = !opening && !inOpening && _target is null && !PartnerBaseSettings.Contains(_settings.ColumnLayers, layer) && !SkipLayer.IsMatch(Plain(layer));
            if ((opening || candidate) && _target is null && Box(block) is (Point3d min, Point3d max)
                && (opening || (Math.Max(max.X - min.X, max.Y - min.Y) * Math.Abs(reference.ScaleFactors.X) <= PartnerRooms.AutoMaxGap + (2 * PartnerRooms.OpeningMargin))))
            {
                string pattern = DynamicName(reference);
                (opening ? Outline.Openings : Outline.Blocks).Add(new PartnerOpening(new[]
                {
                    Flat(new Point3d(min.X, min.Y, 0).TransformBy(inner)), Flat(new Point3d(max.X, min.Y, 0).TransformBy(inner)),
                    Flat(new Point3d(max.X, max.Y, 0).TransformBy(inner)), Flat(new Point3d(min.X, max.Y, 0).TransformBy(inner)),
                })
                {
                    Block = pattern.Length > 0 ? pattern : block.Name, // block động → tên block gốc (mọi bản chèn cùng mẫu chung một câu hỏi)
                    Layer = layer,
                });
            }

            foreach (ObjectId id in block)
            {
                if (_tr.GetObject(id, OpenMode.ForRead) is Entity child && !(child is AttributeDefinition))
                {
                    Visit(child, inner, layer, off, frozen, inOpening || opening, depth + 1);
                }
            }

            _door = outer;
        }

        /// <summary>Khi chép: bản chèn cửa đang duyệt (mẫu + khe) — nét con chép ra mang mã ô cửa (<see cref="TagDoor"/>).</summary>
        private (string Pattern, List<Segment2> Gaps)? _door;

        private string DynamicName(BlockReference reference)
        {
            try
            {
                return reference.IsDynamicBlock && !reference.DynamicBlockTableRecord.IsNull
                    ? ((BlockTableRecord)_tr.GetObject(reference.DynamicBlockTableRecord, OpenMode.ForRead)).Name
                    : string.Empty;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Mặt tường / cạnh cột (đoạn thẳng, cung chia dây), toạ độ thật.</summary>
        private void Collect(List<Vector2> points, bool closed, bool column)
        {
            if (points.Count < 2)
            {
                return;
            }

            if (column && closed && points.Count >= 3)
            {
                Outline.Columns.Add(points);
                return;
            }

            Outline.Walls.AddRange(Polyline2.Segments(points, closed).Where(s => s.Length > TPArch.Core.Geometry.Tolerance.Length));
        }

        private static List<Point3d> Sample(Curve curve)
        {
            var result = new List<Point3d>();
            try
            {
                switch (curve)
                {
                    case Line line:
                        result.Add(line.StartPoint);
                        result.Add(line.EndPoint);
                        break;
                    case Polyline polyline:
                        for (int i = 0; i < polyline.NumberOfVertices; i++)
                        {
                            result.Add(polyline.GetPoint3dAt(i));
                            bool last = i == polyline.NumberOfVertices - 1;
                            if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-9 && (!last || polyline.Closed))
                            {
                                for (int k = 1; k < 8; k++)
                                {
                                    result.Add(polyline.GetPointAtParameter(i + (k / 8.0)));
                                }
                            }
                        }

                        break;
                    case Circle _:
                    case Ellipse _:
                    case Spline _:
                    case Arc _:
                        double start = curve.StartParam, end = curve.EndParam;
                        for (int k = 0; k <= 16; k++)
                        {
                            result.Add(curve.GetPointAtParameter(start + ((end - start) * k / 16.0)));
                        }

                        break;
                    default:
                        for (double p = curve.StartParam; p <= curve.EndParam + 1e-9; p += 1)
                        {
                            result.Add(curve.GetPointAtParameter(Math.Min(p, curve.EndParam)));
                        }

                        break;
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                result.Clear();
            }

            return result;
        }

        /// <summary>4 góc khung bao (toạ độ thật) của đối tượng không phải đường (hatch, solid…); không có khung → rỗng.</summary>
        private static List<Vector2> Extents(Entity entity, Matrix3d transform)
        {
            try
            {
                Extents3d e = entity.GeometricExtents;
                return new[]
                {
                    new Point3d(e.MinPoint.X, e.MinPoint.Y, 0), new Point3d(e.MaxPoint.X, e.MinPoint.Y, 0),
                    new Point3d(e.MaxPoint.X, e.MaxPoint.Y, 0), new Point3d(e.MinPoint.X, e.MaxPoint.Y, 0),
                }.Select(p => Flat(p.TransformBy(transform))).ToList();
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return new List<Vector2>();
            }
        }

        private void Copy(Entity entity, Matrix3d transform, string role)
        {
            if (entity is Polyline2d || entity is Polyline3d || entity is PolyFaceMesh || entity is PolygonMesh)
            {
                return; // đối tượng có đỉnh con: Clone nông không chép đỉnh — chưa hỗ trợ (hiếm trong mặt bằng)
            }

            Entity? copy = null;
            try
            {
                copy = (Entity)entity.Clone();
                try
                {
                    copy.TransformBy(transform);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    Entity scaled = entity.GetTransformedCopy(transform); // co giãn không đều (cung → elip)
                    copy.Dispose();
                    copy = scaled;
                }

                if (copy is Hatch hatch)
                {
                    hatch.Associative = false;
                }

                copy.LayerId = _layerOf!(role);
                _tr.AppendTo(role == LayerIds.Furniture && _furnitureTarget != null ? _furnitureTarget : _target!, copy);
                copy.SetByLayer(); // nét in theo chuẩn của người dùng (câu 7)
                if (_door is (string pattern, List<Segment2> gaps) && role == LayerIds.Door)
                {
                    TagDoor(copy, pattern, gaps); // bấm nét cửa trên mặt bằng phòng → mini panel cửa (30/11)
                }
                if (copy is Hatch filled)
                {
                    try
                    {
                        filled.EvaluateHatch(true); // hatch chép + biến đổi (block cột lồng, lật) phải tính lại vùng tô, không thì tô đặc không hiện (28/11 — "mất hatch cột")
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Giữ như chép.
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                if (copy != null && !copy.IsDisposed && copy.ObjectId.IsNull)
                {
                    copy.Dispose(); // một nét lạ không chép được → bỏ, không làm hỏng cả nền
                }
            }
        }

        /// <summary>
        /// Cột trong block nền = hatch BÊ TÔNG theo vật liệu bê tông của ⚙ Tiêu chuẩn (như cột mô hình — người dùng 28/11 "mất hatch cột", "hatch cột lại nằm ngoài block"),
        /// layer hatch, mật độ theo tỷ lệ bản vẽ.
        /// </summary>
        private void FillColumns(ProjectSettings standards, double viewScale)
        {
            if (_target is null || _columnFills is null || _columnFills.Count == 0)
            {
                return;
            }

            MaterialDefinition? concrete = ConstructionMaterials.Find(standards.Materials, ConstructionMaterials.Concrete);
            string pattern = string.IsNullOrWhiteSpace(concrete?.Hatch) ? "SOLID" : concrete!.Hatch;
            double scale = HatchPatternCatalog.ScaleFor(_db, pattern, concrete?.HatchSpacing ?? 2, viewScale, concrete?.HatchScale ?? 1);
            ObjectId layer = _layerOf!(LayerIds.WallHatch);
            foreach (List<Vector2> column in _columnFills)
            {
                try
                {
                    Hatch fill = _tr.AppendHatch(_target, new[] { (IReadOnlyList<Vector2>)column }, pattern, scale, layer);
                    fill.SetByLayer();
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Vết cột lỗi (tự cắt) — bỏ cột đó.
                }
            }
        }

        /// <summary>Hatch (toạ độ sau biến đổi) có tâm khung bao nằm trong một vết cột.</summary>
        private bool InsideColumn(Entity hatch, Matrix3d transform)
        {
            try
            {
                Extents3d box = hatch.GeometricExtents;
                Point3d a = box.MinPoint.TransformBy(transform);
                Point3d b = box.MaxPoint.TransformBy(transform);
                var center = new Vector2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                return _columnFills!.Any(c => PolygonClip.Contains(c, center));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false;
            }
        }

        /// <summary>Khóa một ô cửa theo mẫu block + góc đầu khung (làm tròn 1 mm) — khớp giữa lúc dò (Outline.Blocks) và lúc chép.</summary>
        private static string OpeningKey(PartnerOpening opening) =>
            opening.Block + "|" + Math.Round(opening.Corners[0].X).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(opening.Corners[0].Y).ToString(CultureInfo.InvariantCulture);

        /// <summary>Lúc chép: bản chèn này là block cửa mà khe tự khép đã nhận (cửa sổ trên layer chưa chỉ) → coi như cửa.</summary>
        private bool IsAutoOpening(BlockReference reference, BlockTableRecord block, Matrix3d inner)
        {
            if (_autoOpenings is null || _autoOpenings.Count == 0 || !(Box(block) is (Point3d min, Point3d max)))
            {
                return false;
            }

            string pattern = DynamicName(reference);
            Vector2 corner = Flat(new Point3d(min.X, min.Y, 0).TransformBy(inner));
            string key = (pattern.Length > 0 ? pattern : block.Name) + "|" + Math.Round(corner.X).ToString(CultureInfo.InvariantCulture) + ","
                + Math.Round(corner.Y).ToString(CultureInfo.InvariantCulture);
            return _autoOpenings.Contains(key);
        }

        /// <summary>Khung bao nội dung block (toạ độ block); rỗng → null.</summary>
        private readonly Dictionary<ObjectId, (Point3d Min, Point3d Max)?> _boxes = new Dictionary<ObjectId, (Point3d Min, Point3d Max)?>();

        private (Point3d Min, Point3d Max)? Box(BlockTableRecord block)
        {
            if (_boxes.TryGetValue(block.ObjectId, out (Point3d Min, Point3d Max)? known))
            {
                return known;
            }

            (Point3d Min, Point3d Max)? found = MeasureBox(block);
            _boxes[block.ObjectId] = found;
            return found;
        }

        private (Point3d Min, Point3d Max)? MeasureBox(BlockTableRecord block)
        {
            Extents3d? box = null;
            foreach (ObjectId id in block)
            {
                if (!(_tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity is AttributeDefinition || !entity.Visible)
                {
                    continue;
                }

                try
                {
                    Extents3d e = entity.GeometricExtents;
                    if (box is Extents3d b)
                    {
                        b.AddExtents(e);
                        box = b;
                    }
                    else
                    {
                        box = e;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // đối tượng không có khung bao
                }
            }

            return box is Extents3d r ? (r.MinPoint, r.MaxPoint) : ((Point3d, Point3d)?)null;
        }

        /// <summary>Đối tượng của tool: có dữ liệu BIM / thẻ XData tool.</summary>
        private bool IsTool(Entity entity)
        {
            foreach (string app in _toolApps)
            {
                using (ResultBuffer? data = entity.GetXDataForApplication(app))
                {
                    if (data != null)
                    {
                        return true;
                    }
                }
            }

            return !entity.ExtensionDictionary.IsNull && EnvelopeStore.Read(_tr, entity) != null;
        }

        /// <summary>Chữ, kích thước, đối tượng 3D / ảnh: không chép (câu 7 — tool tự ghi chữ / dim theo chuẩn).</summary>
        private static bool Skipped(Entity entity) =>
            entity is DBText || entity is MText || entity is Dimension || entity is Leader || entity is MLeader || entity is AttributeDefinition || entity is Table
            || entity is DBPoint || entity is Xline || entity is Ray || entity is Solid3d || entity is Body || entity is RasterImage || entity is Ole2Frame
            || entity is ProxyEntity || entity is Viewport;

        private (string Name, bool Off, bool Frozen) LayerOf(ObjectId id)
        {
            if (_layers.TryGetValue(id, out (string Name, bool Off, bool Frozen) known))
            {
                return known;
            }

            var layer = (LayerTableRecord)_tr.GetObject(id, OpenMode.ForRead);
            (string, bool, bool) result = (layer.Name, layer.IsOff, layer.IsFrozen);
            _layers[id] = result;
            return result;
        }

        /// <summary>Tên layer bỏ dấu tiếng Việt, chữ thường (so với mẫu layer trục / dim).</summary>
        private static string Plain(string text)
        {
            string decomposed = (text ?? string.Empty).Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' || c == 'Đ' ? 'd' : c);
                }
            }

            return sb.ToString().ToLowerInvariant();
        }

        private static Vector2 Flat(Point3d p) => new Vector2(p.X, p.Y);

        private static string Round(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);
    }
}
