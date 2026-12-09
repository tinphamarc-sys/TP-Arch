using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>Kết quả một lượt vẽ / cập nhật bộ dim quét chọn.</summary>
    internal sealed class DimRegionOutcome
    {
        /// <summary>Số dim của bộ sau lượt này (kể cả dim sửa tay còn giữ).</summary>
        public int Dims { get; set; }

        public int Hand { get; set; }

        public int Created { get; set; }

        public int Erased { get; set; }

        /// <summary>Bộ không còn gì (đối tượng đã quét bị xóa hết / người dùng xóa hết dim) → đã bỏ khỏi sổ.</summary>
        public bool Dropped { get; set; }

        /// <summary>Bộ dim cũ theo lưới (R6b) vừa được thay.</summary>
        public int LegacyReplaced { get; set; }

        public string RegionId { get; set; } = string.Empty;

        /// <summary>
        /// Cả cụm hình + dim vừa bị biến đổi mà tool không nhận lại được (MIRROR / SCALE…): dim GIỮ NGUYÊN, bộ chuyển Riêng (mục 29 — không vẽ thêm bộ thứ hai đè lên). Người
        /// dùng bấm Cập nhật / Gốc trên mini panel hoặc quét dim lại để vẽ lại.
        /// </summary>
        public bool Unmatched { get; set; }
    }

    /// <summary>
    /// Bộ dim QUÉT CHỌN (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1 — người dùng chốt 08/12): dim AutoCAD RỜI trong Model (dấu XData
    /// <see cref="DimRegionRules.XDataApp"/>), cùng luật xếp hàng / kiểu dim / chân gióng / chỗ chữ với dim tự động đã duyệt (<see cref="FillDims"/>, AGENTS.md mục 30).
    /// Vẽ lại chỉ đụng dim ĐỔI (mục 33): dim chưa đổi không mở ghi; dim người dùng sửa tay giữ nguyên, dim họ xóa không vẽ lại (mục 29).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private List<(ObjectId Id, PlacedGrid Grid)>? _dimGrids;
        private List<Segment2>? _dimAxes;
        private Dictionary<string, long>? _dimWallHandles;

        /// <summary>Đối tượng người dùng quét → handle các đối tượng ĐO ĐƯỢC (nét tim tường, cột, block nhóm, nét / block CAD). Chữ, dim, hatch, ký hiệu tool bị bỏ qua.</summary>
        public List<long> DimMembers(IEnumerable<ObjectId> selected)
        {
            var result = new List<long>();
            var seen = new HashSet<long>();
            void Take(long handle)
            {
                if (handle != 0 && seen.Add(handle))
                {
                    result.Add(handle);
                }
            }

            foreach (ObjectId id in selected ?? Enumerable.Empty<ObjectId>())
            {
                if (id.IsNull || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                if (entity is Dimension || entity is DBText || entity is MText || entity is Leader || entity is MLeader || entity is Table || entity is Viewport
                    || HasXData(entity, DeployTag.App) || HasXData(entity, DimRegionRules.XDataApp) || GridAxisCarrier.Is(entity) || LevelAxes.IsCarrier(entity))
                {
                    continue;
                }

                if (WallEntities.RegionTag(entity) is { } tag)
                {
                    // Nét bao / hatch / nét trát của tường: đo theo TƯỜNG (nét bao bị vẽ lại mỗi lần tường đổi — handle không bền).
                    List<long> walls = RegionWalls(entity, tag.WallId);
                    if (walls.Count > 0)
                    {
                        walls.ForEach(Take);
                        continue;
                    }
                }

                if (entity is Hatch)
                {
                    continue;
                }

                if (entity is BlockReference group && GroupBlockSpaces.IsGroup(_tr, group.BlockTableRecord))
                {
                    Take(entity.Handle.Value); // block nhóm (tầng, block đối tác đã chuẩn hóa): đo các tường / cột bên trong
                    continue;
                }

                if (!entity.ExtensionDictionary.IsNull)
                {
                    DataEnvelope? envelope = EnvelopeStore.Read(_tr, entity);
                    if (WallStorage.IsWall(envelope) || TPArch.Core.Components.ColumnStorage.IsColumn(envelope))
                    {
                        Take(entity.Handle.Value);
                        continue;
                    }

                    if (OpeningRefStorage.IsOpeningRef(envelope))
                    {
                        try
                        {
                            Take(OpeningRefStorage.Serializer.Unwrap(envelope!).WallHandle); // cửa: đo theo tường chứa nó (mép ô cửa nằm trong dữ liệu tường)
                        }
                        catch (System.Exception)
                        {
                            // Dữ liệu cửa hỏng: bỏ qua.
                        }

                        continue;
                    }

                    if (envelope != null)
                    {
                        continue; // đối tượng khác của tool (lưới, bóng trục, ký hiệu, tag, khung…) — không phải thứ để đo
                    }
                }

                if (entity is Curve || entity is BlockReference)
                {
                    Take(entity.Handle.Value); // nét / block CAD chưa chuẩn hóa (V8-5): đo điểm đầu / đỉnh / khung bao
                }
            }

            return result;
        }

        /// <summary>
        /// Lệnh Dim (<c>TPA_DIM_AUTO</c>): vẽ bộ dim cho các đối tượng vừa quét. Trùng đối tượng với bộ đã có → gộp vào bộ đó (không vẽ hai bộ đè nhau); người dùng chủ động dim
        /// lại nên đoạn họ đã xóa dim được vẽ lại, dim sửa tay vẫn giữ. Bộ dim cũ theo lưới (R6b) của lưới chứa tường vừa quét bị thay.
        /// </summary>
        public DimRegionOutcome DimSelection(DimRegionSet set, IReadOnlyCollection<long> members, double angle, string sides)
        {
            DimRegion region = DimRegionRules.Adopt(set, members, out List<DimRegion> absorbed);
            if (!set.Regions.Contains(region))
            {
                region.Angle = angle;
                region.Sides = DimRegionRules.NormalizeSides(sides);
                set.Regions.Add(region);
            }
            else if (Math.Abs(Angles.Normalize(angle - region.Angle + Math.PI) - Math.PI) > DimRegionRules.TurnTolerance)
            {
                // Quét lại bộ đã có khi UCS đã xoay khác lúc trước (vd. vừa xoay tường mà không xoay dim): dim theo UCS HIỆN TẠI. Khóa đoạn đo cũ hết nghĩa → dim tool vẽ
                // được vẽ lại hết (xóa chữ ký), dim sửa tay thành dim thường của người dùng.
                region.Angle = angle;
                region.Items.ForEach(i => i.Sig = string.Empty);
                DimSource turned = ReadDimSource(region);
                region.OriginX = turned.Min.X;
                region.OriginY = turned.Min.Y;
                region.MinX = turned.Min.X;
                region.MinY = turned.Min.Y;
                region.MaxX = turned.Max.X;
                region.MaxY = turned.Max.Y;
            }

            foreach (DimRegion other in absorbed)
            {
                region.Items.AddRange(other.Items); // dim của bộ bị gộp: không khớp đoạn đo của bộ này → tool vẽ thì xóa, sửa tay thì thả thành dim thường
                set.Regions.Remove(other);
            }

            region.Removed.Clear();
            DimRegionOutcome outcome = SyncDimRegion(set, region, discardEdits: false, userRun: true);
            outcome.LegacyReplaced = DropGridDimSets(region);
            return outcome;
        }

        /// <summary>Bộ dim có cần cập nhật không (đối tượng đã quét đổi → đoạn đo đổi, hoặc cả mặt bằng vừa dời). CHỈ ĐỌC — gọi lúc rảnh.</summary>
        public bool DimRegionNeedsSync(DimRegion region)
        {
            Dictionary<long, DimItemState> states = ReadDimStates(region);
            if (region.Items.Count > 0 && states.Count == 0)
            {
                return false; // người dùng đã xóa hết dim của bộ → không tự vẽ lại (mục 29)
            }

            DimWork work = PlanDimRegion(region, states, discardEdits: false, write: false);
            return work.Plan.Changes || work.Turned || work.Move.Length > DimRegionRules.Still;
        }

        /// <summary>Câu báo khi cả cụm bị lật / phóng kèm dim mà tool không nhận lại được bộ dim.</summary>
        public const string UnmatchedMessage = "Bộ dim không còn khớp hình — giữ nguyên, đã chuyển Riêng (bấm Gốc để vẽ lại).";

        /// <summary>
        /// ⟳ (<c>ViewUpdater.UpdateAll</c>): soát mọi bộ dim đang Đồng bộ — bắt cả sửa mà bộ theo dõi không thấy (LISP, sửa trong block, file đối tác). Bộ không đổi chỉ bị
        /// ĐỌC; bản ghi chỉ ghi khi có bộ đổi. Trả số bộ đã cập nhật.
        /// </summary>
        public int SyncFollowingDimRegions()
        {
            if (BlockEditState.IsEditing())
            {
                return 0; // đang REFEDIT / BEDIT: dim vẽ lúc này lọt vào block đang sửa (bài học 16/11)
            }

            DimRegionSet? set = DimRegionStore.Read(_tr, _db);
            if (set is null || set.Regions.Count == 0)
            {
                return 0; // chưa có bộ dim / bản ghi không đọc được (không ghi đè)
            }

            int changed = 0;
            foreach (DimRegion region in set.Regions.Where(r => r.Follows).ToList())
            {
                try
                {
                    if (!DimRegionNeedsSync(region))
                    {
                        continue;
                    }

                    if (SyncDimRegion(set, region, discardEdits: false, userRun: false).Unmatched)
                    {
                        Warnings.Add(UnmatchedMessage);
                    }

                    changed++;
                }
                catch (System.Exception ex)
                {
                    // Một bộ dim hỏng không được làm hỏng cả lượt ⟳ (khung, bộ triển khai… vẫn phải cập nhật).
                    ProjectRuntime.Logger?.Error("Lỗi khi cập nhật một bộ dim quét chọn.", ex);
                    Warnings.Add("Có bộ dim chưa cập nhật được — quét dim lại vùng đó.");
                }
            }

            if (changed > 0)
            {
                DimRegionStore.Write(_tr, _db, set);
            }

            return changed;
        }

        /// <summary>
        /// Cập nhật một bộ dim theo đối tượng đã quét: giữ dim chưa đổi (không mở ghi), xóa dim tool vẽ đã hết đoạn đo, vẽ dim mới, giữ dim sửa tay, không vẽ lại đoạn người
        /// dùng đã xóa dim. <paramref name="discardEdits"/> (↺ Gốc): bỏ mọi sửa tay. Bộ hết đối tượng / hết dim → bỏ khỏi <paramref name="set"/>. <paramref name="adopt"/>:
        /// người dùng chủ động cập nhật (mini panel) — hình đã bị lật / phóng kèm dim thì vẽ lại cho khớp thay vì báo "không khớp".
        /// </summary>
        public DimRegionOutcome SyncDimRegion(DimRegionSet set, DimRegion region, bool discardEdits, bool userRun, bool adopt = false)
        {
            var outcome = new DimRegionOutcome { RegionId = region.Id };
            Dictionary<long, DimItemState> states = ReadDimStates(region);
            if (userRun)
            {
                region.Items.RemoveAll(i => !states.ContainsKey(i.Handle)); // người dùng bấm lệnh: dim đã xóa được vẽ lại
            }
            else if (region.Items.Count > 0 && states.Count == 0)
            {
                set.Regions.Remove(region); // người dùng xóa hết dim của bộ → bỏ bộ, không vẽ lại
                outcome.Dropped = true;
                return outcome;
            }

            DimWork work = PlanDimRegion(region, states, discardEdits, write: true, adopt: userRun || adopt);
            DimPlan plan = work.Plan;
            if (work.Unmatched)
            {
                // Cả cụm bị lật / phóng kèm dim, tool không nhận lại được: KHÔNG thả dim cũ rồi vẽ bộ mới đè lên — giữ nguyên, thôi tự theo, báo ngắn (mục 29).
                region.Own = true;
                outcome.Unmatched = true;
                outcome.Dims = states.Count;
                outcome.Hand = states.Count;
                return outcome;
            }

            foreach (long handle in plan.Erase)
            {
                if (OpenDim(handle, OpenMode.ForWrite) is RotatedDimension old)
                {
                    old.Erase();
                    outcome.Erased++;
                }
            }

            foreach (long handle in plan.Release)
            {
                if (OpenDim(handle, OpenMode.ForWrite) is RotatedDimension kept)
                {
                    ClearXData(kept, DimRegionRules.XDataApp); // dim người dùng đã sửa mà đoạn đo hết còn → thành dim thường của họ, KHÔNG xóa
                }
            }

            List<DimRegionItem> items = plan.Keep.ToList();
            if (plan.Create.Count > 0)
            {
                var space = (BlockTableRecord)_tr.GetObject(work.Source.Space, OpenMode.ForWrite);
                ObjectId layer = Layer(LayerIds.Dim);
                SymbolTables.EnsureRegApp(_tr, _db, DimRegionRules.XDataApp);
                foreach (DimWanted wanted in plan.Create)
                {
                    RotatedDimension dimension = DrawRegionDim(space, region, wanted, work, layer);
                    DimItemState state = DimState(dimension);
                    items.Add(new DimRegionItem
                    {
                        Key = wanted.Key,
                        Handle = dimension.Handle.Value,
                        Sig = wanted.Sig,
                        Shape = state.Shape,
                        AnchorX = state.Anchor.X,
                        AnchorY = state.Anchor.Y,
                    });
                    outcome.Created++;
                }
            }

            region.Items = items;
            region.Removed = plan.Removed.ToList();
            region.Members = work.Source.Alive;
            region.OriginX = work.Origin.X;
            region.OriginY = work.Origin.Y;
            region.MinX = work.Source.Min.X;
            region.MinY = work.Source.Min.Y;
            region.MaxX = work.Source.Max.X;
            region.MaxY = work.Source.Max.Y;
            outcome.Dims = items.Count;
            outcome.Hand = plan.Hand;
            if (items.Count == 0)
            {
                // Không còn dim nào (đối tượng đã quét bị xóa hết / không có đoạn nào đo được): bỏ bộ khỏi sổ.
                set.Regions.Remove(region);
                outcome.Dropped = true;
            }

            return outcome;
        }

        /// <summary>Xóa cả bộ dim (thùng rác trên mini panel): mọi dim của bộ, kể cả dim đã sửa tay — người dùng chủ động xóa.</summary>
        public int EraseDimRegion(DimRegionSet set, DimRegion region)
        {
            int erased = 0;
            foreach (DimRegionItem item in region.Items)
            {
                if (OpenDim(item.Handle, OpenMode.ForWrite) is RotatedDimension dimension)
                {
                    dimension.Erase();
                    erased++;
                }
            }

            set.Regions.Remove(region);
            return erased;
        }

        /// <summary>Số dim còn trên bản vẽ + số dim người dùng đã sửa tay của một bộ (mini panel). CHỈ ĐỌC.</summary>
        public (int Count, int Hand) DimRegionCounts(DimRegion region)
        {
            Dictionary<long, DimItemState> states = ReadDimStates(region);
            int hand = region.Items.Count(i => states.TryGetValue(i.Handle, out DimItemState? s)
                && (!string.Equals(s.Shape, i.Shape, StringComparison.Ordinal) || s.Anchor.DistanceTo(i.Anchor) > DimRegionRules.Still));
            return (states.Count, hand);
        }

        /// <summary>Mã bộ dim ghi trên một dim (XData); không phải dim của bộ nào → null.</summary>
        internal static string? DimRegionIdOf(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(DimRegionRules.XDataApp))
            {
                if (data is null)
                {
                    return null;
                }

                return data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string).FirstOrDefault();
            }
        }

        /// <summary>Trạng thái hiện tại của một dim thẳng: vân tay hình không phụ thuộc chỗ đặt + điểm gốc gióng thứ nhất.</summary>
        internal static DimItemState DimState(RotatedDimension dimension)
        {
            Vector2 x1 = dimension.XLine1Point.ToVector2();
            Vector2 x2 = dimension.XLine2Point.ToVector2();
            // Điểm đường dim: AutoCAD tự trượt điểm này DỌC đường dim (về phía gốc gióng thứ hai) → chỉ lấy khoảng cách NGANG đường dim, không lấy chỗ dọc.
            Vector2 normal = Angles.Direction(dimension.Rotation + (Math.PI / 2));
            Vector2 line = x1 + (normal * (dimension.DimLinePoint.ToVector2() - x1).Dot(normal));
            Vector2? text = dimension.UsingDefaultTextPosition ? (Vector2?)null : dimension.TextPosition.ToVector2();
            // Layer + kiểu dim theo HANDLE (đổi tên layer / kiểu dim — RENAME, LAYTRANS của đối tác — không phải sửa tay; chuyển dim sang layer / kiểu khác mới là sửa tay).
            return new DimItemState(
                DimRegionRules.Shape(x1, x2, line, dimension.Rotation, text, dimension.DimensionText, dimension.LayerId.Handle.ToString(), dimension.DimensionStyle.Handle.ToString()),
                x1,
                dimension.Rotation);
        }

        private sealed class DimSource
        {
            public List<SectionSolid> Walls { get; } = new List<SectionSolid>();

            public List<Vector2> Loose { get; } = new List<Vector2>();

            /// <summary>Handle các đối tượng đã quét còn trên bản vẽ và còn đo được.</summary>
            public List<long> Alive { get; } = new List<long>();

            /// <summary>Đối tượng trong block nhóm đã đo qua bản chèn của block — không đo lần hai khi chính nó cũng là thành viên.</summary>
            public HashSet<ObjectId> Done { get; } = new HashSet<ObjectId>();

            private readonly HashSet<long> _alive = new HashSet<long>();

            public void Keep(long handle)
            {
                if (handle != 0 && _alive.Add(handle))
                {
                    Alive.Add(handle);
                }
            }

            public Vector2 Min { get; set; }

            public Vector2 Max { get; set; }

            /// <summary>Không gian (Model / layout) chứa đối tượng đã quét — dim mới vẽ vào đây.</summary>
            public ObjectId Space { get; set; }

            public bool Any => Walls.Count > 0 || Loose.Count > 0;
        }

        private sealed class DimWork
        {
            public DimWork(DimSource source, DimPlan plan)
            {
                Source = source;
                Plan = plan;
            }

            public DimSource Source { get; }

            public DimPlan Plan { get; }

            /// <summary>Vectơ dời nguyên khối (toạ độ khung).</summary>
            public Vector2 Move { get; set; }

            /// <summary>Cả cụm hình + dim bị XOAY nguyên khối: tool nhận lại (đổi góc khung của bộ, dim giữ nguyên). Đường chỉ đọc chỉ báo, đường ghi đã đổi xong.</summary>
            public bool Turned { get; set; }

            /// <summary>Cả cụm bị biến đổi kèm dim mà không nhận lại được (MIRROR / SCALE…) — xem <see cref="DimRegionOutcome.Unmatched"/>.</summary>
            public bool Unmatched { get; set; }

            public Vector2 Origin { get; set; }

            public double Scale { get; set; }

            public ObjectId Style { get; set; }

            public double TextHeight { get; set; }
        }

        /// <summary>
        /// Lập kế hoạch cho một bộ. <paramref name="write"/> = false: CHỈ ĐỌC (không đổi <paramref name="region"/>, không tạo kiểu dim). <paramref name="adopt"/>: người dùng
        /// chủ động cập nhật — cụm bị lật / phóng thì coi dim hiện có là của tool rồi vẽ lại cho khớp (không báo "không khớp").
        /// </summary>
        private DimWork PlanDimRegion(DimRegion region, Dictionary<long, DimItemState> states, bool discardEdits, bool write, bool adopt = false, bool rebased = false)
        {
            DimSource source = ReadDimSource(region);
            if (!source.Any)
            {
                // Đối tượng đã quét không còn: dim tool vẽ xóa đi, dim người dùng đã sửa thả thành dim thường.
                return new DimWork(source, DimRegionRules.Reconcile(region, Array.Empty<DimWanted>(), states, Vector2.Zero, discardEdits)) { Origin = region.Origin };
            }

            Vector2 move = DimRegionRules.WholeMove(region, source.Min, source.Max);
            // Phần lớn dim cùng khác lúc tool vẽ = cả cụm vừa bị biến đổi kèm dim (người dùng có thể quét sót vài dim), không phải sửa tay từng dim.
            HashSet<long> changed = rebased || discardEdits
                ? new HashSet<long>()
                : DimRegionRules.ChangedDims(region, states, DimRegionRules.ToWorld(move, region.Angle), out _);
            bool bulk = DimRegionRules.BulkChange(changed.Count, states.Count);
            if (bulk && DimRegionRules.CommonTurn(region, states, changed) is double turn && turn != 0)
            {
                // ROTATE cả hình kèm dim (mục 29 — tool nhận lại): khung của bộ xoay theo, trong khung mới hình giữ nguyên cỡ → mọi dim giữ nguyên.
                double old = region.Angle;
                region.Angle = Angles.Normalize(old + turn);
                DimSource turnedSource = ReadDimSource(region);
                bool rigid = turnedSource.Any && DimRegionRules.SameSize(region, turnedSource.Min, turnedSource.Max);
                if (!write || !rigid)
                {
                    region.Angle = old; // đường chỉ đọc không đổi gì; hình không xoay theo dim (chỉ dim bị xoay) → xét như không nhận được
                }

                if (rigid && !write)
                {
                    return new DimWork(source, new DimPlan()) { Turned = true, Origin = region.Origin };
                }

                if (rigid)
                {
                    DimRegionRules.Rebase(region, states, turnedSource.Min, turnedSource.Max, changed);
                    DimWork again = PlanDimRegion(region, states, discardEdits, write, adopt, rebased: true);
                    again.Turned = true;
                    return again;
                }
            }
            Vector2 origin = region.Items.Count == 0 ? source.Min : region.Origin + move;
            double scale = ScaleAt(DimRegionRules.ToWorld((source.Min + source.Max) / 2, region.Angle)); // tỷ lệ tầng của lưới chứa tâm vùng (B6c1), không lưới → Cài đặt
            double space = _settings.Dim.Spacing(scale);
            ObjectId style = write ? EnsureDimStyle(scale) : FindDimStyle(scale);
            double textHeight = style.IsNull ? TextHeight : DimStyles.TextHeight(_tr, style, TextHeight);
            (List<double> xs, List<double> ys) = DimRegionRules.AxisStations(DimAxisSegments(region.Angle), source.Min, source.Max);
            List<DimChain> chains = AnnotationRules.FreeDimChains(source.Walls, source.Loose, xs, ys, space, region.Sides);
            List<DimWanted> wanted = DimRegionRules.Wanted(chains, origin, space, textHeight);
            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, DimRegionRules.ToWorld(move, region.Angle), discardEdits);
            if (bulk && DimRegionRules.BulkChange(plan.Release.Count, states.Count))
            {
                // Phần lớn dim cùng khác lúc tool vẽ VÀ không còn khớp đoạn đo nào: cả cụm vừa bị MIRROR / SCALE… kèm dim.
                if (adopt && write)
                {
                    // Người dùng bấm cập nhật: dim hiện có coi là của tool → xóa cái lệch, vẽ lại cho khớp.
                    DimRegionRules.Rebase(region, states, source.Min, source.Max, changed);
                    return PlanDimRegion(region, states, discardEdits, write, adopt, rebased: true);
                }

                return new DimWork(source, plan) { Move = move, Origin = origin, Scale = scale, Style = style, TextHeight = textHeight, Unmatched = true };
            }

            return new DimWork(source, plan) { Move = move, Origin = origin, Scale = scale, Style = style, TextHeight = textHeight };
        }

        /// <summary>Một dim của bộ — vẽ y như <see cref="FillDims"/> (chân gióng 1 × dimspace, số giữa đoạn, đoạn ngắn đặt số ra ngoài / lên hàng 2).</summary>
        private RotatedDimension DrawRegionDim(BlockTableRecord space, DimRegion region, DimWanted wanted, DimWork work, ObjectId layer)
        {
            Point3d World(Vector2 frame) => DimRegionRules.ToWorld(frame, region.Angle).ToPoint3d();
            double rotation = (wanted.Horizontal ? 0 : Math.PI / 2) + region.Angle;
            var dimension = new RotatedDimension(rotation, World(wanted.Point(wanted.A, wanted.Foot)), World(wanted.Point(wanted.B, wanted.Foot)),
                World(wanted.Point((wanted.A + wanted.B) / 2, wanted.Line)), string.Empty, work.Style);
            Add(space, dimension, layer);
            dimension.DimensionStyle = work.Style; // SetDatabaseDefaults (trong Add) đã đặt về kiểu dim hiện hành
            dimension.Dimtix = true;
            if (wanted.TextMoved)
            {
                Vector2 up = Angles.Direction(rotation + (Math.PI / 2));
                double t = work.TextHeight;
                Vector2 position = DimRegionRules.ToWorld(wanted.Point(wanted.TextAt, wanted.Line), region.Angle) + (up * ((0.8 * work.Scale) + (t / 2) + (wanted.TextRow * t * 1.2)));
                dimension.Dimtmove = 2;
                dimension.TextPosition = position.ToPoint3d();
            }

            dimension.RecomputeDimensionBlock(true);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, DimRegionRules.XDataApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, region.Id)))
            {
                dimension.XData = buffer;
            }

            return dimension;
        }

        /// <summary>Đọc các đối tượng đã quét của bộ → khối tường (mặt hoàn thiện) + điểm rời, trong toạ độ KHUNG của bộ.</summary>
        private DimSource ReadDimSource(DimRegion region)
        {
            var source = new DimSource { Space = SymbolUtilityServices.GetBlockModelSpaceId(_db) };
            bool spaceFound = false;
            var members = new List<(long Handle, Entity Entity, bool Group)>();
            foreach (long handle in region.Members)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsNull && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    members.Add((handle, entity, entity is BlockReference reference && GroupBlockSpaces.IsGroup(_tr, reference.BlockTableRecord)));
                }
            }

            // Bản chèn block nhóm TRƯỚC: tường / cột bên trong đo qua bản chèn (gộp phép dời của nó); chính chúng cũng là thành viên (để Mở block / Trả block — nội dung
            // ra Model với handle cũ — bộ dim không mất) nhưng không đo lần hai.
            foreach ((long handle, Entity entity, bool group) in members.OrderBy(m => m.Group ? 0 : 1))
            {
                if (!group && source.Done.Contains(entity.ObjectId))
                {
                    continue;
                }

                var owner = (BlockTableRecord)_tr.GetObject(entity.OwnerId, OpenMode.ForRead);
                if (!owner.IsLayout)
                {
                    // Thành viên nằm trong định nghĩa block nhóm mà bản chèn không (còn) là thành viên — vd. quét lúc block đang mở rồi Lưu: đo qua bản chèn gốc của block.
                    // Bản chèn đã bị xóa → thôi đo (dim của block đó đi theo).
                    if (GroupBlockSpaces.Read(_tr, owner.ObjectId) is GroupBlockData data
                        && GroupBlockSpaces.SourceReference(_tr, _db, owner, data) is ObjectId sourceId && !sourceId.IsNull && !sourceId.IsErased
                        && _tr.GetObject(sourceId, OpenMode.ForRead) is BlockReference sourceReference)
                    {
                        AddDimSource(sourceReference, region.Angle, source);
                    }

                    continue;
                }

                int before = source.Walls.Count + source.Loose.Count;
                AddDimSource(entity, region.Angle, source);
                if (source.Walls.Count + source.Loose.Count == before && !group)
                {
                    continue;
                }

                source.Keep(handle);
                if (!spaceFound)
                {
                    source.Space = owner.ObjectId;
                    spaceFound = true;
                }
            }

            List<Vector2> all = source.Walls.SelectMany(w => w.Footprint).Concat(source.Loose).ToList();
            if (all.Count > 0)
            {
                source.Min = new Vector2(all.Min(p => p.X), all.Min(p => p.Y));
                source.Max = new Vector2(all.Max(p => p.X), all.Max(p => p.Y));
            }

            return source;
        }

        private void AddDimSource(Entity entity, double angle, DimSource source)
        {
            Vector2 Frame(Vector2 world) => DimRegionRules.ToFrame(world, angle);
            if (entity is BlockReference reference && GroupBlockSpaces.IsGroup(_tr, reference.BlockTableRecord))
            {
                // Block nhóm: định nghĩa giữ toạ độ thật (ADR-0022) — bản chèn bị dời / xoay thì gộp phép biến đổi của nó.
                Matrix3d transform = reference.BlockTransform;
                bool identity = transform.IsEqualTo(Matrix3d.Identity);
                Vector2 Map(Vector2 p) => identity ? p : new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2();
                source.Keep(reference.Handle.Value); // bản chèn luôn là thành viên — kể cả lúc block đang mở (định nghĩa rỗng, nội dung ở Model với handle cũ)
                var record = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                foreach (ObjectId childId in record)
                {
                    if (childId.IsErased || !source.Done.Add(childId) || !(_tr.GetObject(childId, OpenMode.ForRead) is Entity child) || child.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    if (TryReadWall(child) is Wall inner)
                    {
                        if (!identity)
                        {
                            CoordinateSystem3d cs = transform.CoordinateSystem3d;
                            WallTransform.Apply(inner, Map, cs.Xaxis.CrossProduct(cs.Yaxis).DotProduct(Vector3d.ZAxis) < 0);
                        }

                        AddDimWall(inner, angle, source);
                        source.Keep(child.Handle.Value);
                    }
                    else if (TryReadColumn(child) is TPArch.Core.Components.Column innerColumn)
                    {
                        source.Loose.AddRange(SectionSolids.FromColumn(innerColumn).Footprint.Select(p => Frame(Map(p))));
                        source.Keep(child.Handle.Value);
                    }
                }

                return;
            }

            if (TryReadWall(entity) is Wall wall)
            {
                AddDimWall(wall, angle, source);
                return;
            }

            if (TryReadColumn(entity) is TPArch.Core.Components.Column column)
            {
                source.Loose.AddRange(SectionSolids.FromColumn(column).Footprint.Select(Frame)); // cột: bốn góc vào hàng chi tiết của phía gần nó
                return;
            }

            switch (entity)
            {
                case Line line:
                    source.Loose.Add(Frame(line.StartPoint.ToVector2()));
                    source.Loose.Add(Frame(line.EndPoint.ToVector2()));
                    break;
                case Polyline polyline:
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        source.Loose.Add(Frame(polyline.GetPoint3dAt(i).ToVector2()));
                    }

                    break;
                case Arc arc:
                    source.Loose.Add(Frame(arc.StartPoint.ToVector2()));
                    source.Loose.Add(Frame(arc.EndPoint.ToVector2()));
                    break;
                case Circle circle:
                    Vector2 center = Frame(circle.Center.ToVector2());
                    source.Loose.Add(center + new Vector2(-circle.Radius, -circle.Radius));
                    source.Loose.Add(center + new Vector2(circle.Radius, circle.Radius));
                    break;
                default:
                    try
                    {
                        // Block / nét khác: bốn góc khung bao.
                        Extents3d box = entity.GeometricExtents;
                        source.Loose.Add(Frame(new Vector2(box.MinPoint.X, box.MinPoint.Y)));
                        source.Loose.Add(Frame(new Vector2(box.MaxPoint.X, box.MinPoint.Y)));
                        source.Loose.Add(Frame(new Vector2(box.MaxPoint.X, box.MaxPoint.Y)));
                        source.Loose.Add(Frame(new Vector2(box.MinPoint.X, box.MaxPoint.Y)));
                    }
                    catch (System.Exception)
                    {
                        // Đối tượng không có khung bao (block rỗng…): không đo được.
                    }

                    break;
            }
        }

        private static void AddDimWall(Wall wall, double angle, DimSource source)
        {
            if (Math.Abs(angle) > 1e-12)
            {
                Wall local = WallStorage.Clone(wall);
                local.Path = wall.Path.Select(v =>
                {
                    Vector2 p = DimRegionRules.ToFrame(new Vector2(v.X, v.Y), angle);
                    return new WallVertex(p.X, p.Y, v.Bulge);
                }).ToList();
                wall = local;
            }

            try
            {
                source.Walls.AddRange(SectionSolids.FromWallFinished(wall)); // dim tới mặt lớp vữa (AGENTS.md mục 30)
            }
            catch (ArgumentException)
            {
                // Tường dữ liệu không hợp lệ: bỏ qua, vẽ lại tường sẽ báo.
            }
        }

        private Wall? TryReadWall(Entity entity)
        {
            try
            {
                return WallEntities.TryRead(_tr, entity, out Wall wall) ? wall : null;
            }
            catch (System.Exception)
            {
                return null; // dữ liệu tường hỏng / bản mới hơn
            }
        }

        private TPArch.Core.Components.Column? TryReadColumn(Entity entity)
        {
            if (entity.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(_tr, entity);
            if (!TPArch.Core.Components.ColumnStorage.IsColumn(envelope))
            {
                return null;
            }

            try
            {
                return TPArch.Core.Components.ColumnStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private Dictionary<long, DimItemState> ReadDimStates(DimRegion region)
        {
            var states = new Dictionary<long, DimItemState>();
            foreach (DimRegionItem item in region.Items)
            {
                if (!states.ContainsKey(item.Handle) && OpenDim(item.Handle, OpenMode.ForRead) is RotatedDimension dimension)
                {
                    states[item.Handle] = DimState(dimension);
                }
            }

            return states;
        }

        /// <summary>Dim của bộ theo handle; đã xóa / handle giờ là thứ khác / không còn dấu của bộ → null.</summary>
        private RotatedDimension? OpenDim(long handle, OpenMode mode)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsNull || id.IsErased
                || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(RotatedDimension))))
            {
                return null;
            }

            var dimension = (RotatedDimension)_tr.GetObject(id, OpenMode.ForRead);
            if (DimRegionIdOf(dimension) is null)
            {
                return null;
            }

            // Mở ghi cả khi layer dim đang KHÓA (người dùng / đối tác khóa layer) — UpgradeOpen ném eOnLockedLayer làm hỏng cả lượt ⟳.
            return mode == OpenMode.ForWrite ? (RotatedDimension)_tr.GetObject(id, OpenMode.ForWrite, false, true) : dimension;
        }

        /// <summary>Tường của một nét bao / hatch / nét trát: theo mã tường ghi trên nét, hoặc theo dữ liệu vùng gộp trên polyline biên ngoài.</summary>
        private List<long> RegionWalls(Entity entity, string wallId)
        {
            var ids = new List<string>();
            if (!string.IsNullOrEmpty(wallId))
            {
                ids.Add(wallId);
            }
            else
            {
                DBObject outer = entity;
                if (WallEntities.RegionLoopTag(entity) is { } loop && loop.Outer != 0 && loop.Outer != entity.Handle.Value
                    && _db.TryGetObjectId(new Handle(loop.Outer), out ObjectId outerId) && !outerId.IsNull && !outerId.IsErased)
                {
                    outer = _tr.GetObject(outerId, OpenMode.ForRead);
                }

                if (WallEntities.ReadRegion(_tr, outer) is WallRegionData data)
                {
                    ids.AddRange(data.WallIds);
                }
            }

            var result = new List<long>();
            if (ids.Count == 0)
            {
                return result;
            }

            if (_dimWallHandles is null)
            {
                _dimWallHandles = new Dictionary<string, long>(StringComparer.Ordinal);
                foreach ((ObjectId id, Wall wall) in WallEntities.InSpace(_tr, SymbolUtilityServices.GetBlockModelSpaceId(_db)))
                {
                    if (!string.IsNullOrEmpty(wall.Id) && !_dimWallHandles.ContainsKey(wall.Id))
                    {
                        _dimWallHandles[wall.Id] = id.Handle.Value;
                    }
                }
            }

            foreach (string id in ids)
            {
                if (_dimWallHandles.TryGetValue(id, out long handle))
                {
                    result.Add(handle);
                }
            }

            return result;
        }

        private List<(ObjectId Id, PlacedGrid Grid)> DimGrids() => _dimGrids ??= AllGrids().ToList();

        /// <summary>Mọi trục THẲNG của các lưới trong bản vẽ, toạ độ khung của bộ — trục đi qua vùng cho hàng trục + hàng tổng (không có → mặt ngoài → mặt ngoài).</summary>
        private List<Segment2> DimAxisSegments(double angle)
        {
            if (_dimAxes is null)
            {
                // Dựng lưới MỘT lần cho cả lượt (mục 33 — nhiều bộ dim không dựng lại lưới từng bộ); toạ độ thật, đổi sang khung từng bộ ở dưới.
                _dimAxes = new List<Segment2>();
                foreach ((ObjectId _, PlacedGrid grid) in DimGrids())
                {
                    GridLayoutResult layout;
                    try
                    {
                        layout = grid.Layout(0, _settings.Grid);
                    }
                    catch (System.Exception)
                    {
                        continue; // lưới dữ liệu lỗi: coi như không có trục
                    }

                    foreach (LaidOutAxis axis in layout.Axes)
                    {
                        if (!axis.Curve.IsArc)
                        {
                            _dimAxes.Add(new Segment2(axis.Curve.Start, axis.Curve.End));
                        }
                    }
                }
            }

            return _dimAxes.Select(a => new Segment2(DimRegionRules.ToFrame(a.Start, angle), DimRegionRules.ToFrame(a.End, angle))).ToList();
        }

        /// <summary>Kiểu dim mẫu theo tỷ lệ nếu ĐÃ có (đường chỉ đọc không được tạo kiểu).</summary>
        private ObjectId FindDimStyle(double scale)
        {
            string name = (_settings.Dim?.Style ?? new DimStyleSpec()).NameFor(scale);
            var table = (DimStyleTable)_tr.GetObject(_db.DimStyleTableId, OpenMode.ForRead);
            return table.Has(name) ? table[name] : ObjectId.Null;
        }

        /// <summary>Bộ dim cũ theo lưới (block bộ dim R6b) của các lưới chứa tường vừa quét → bỏ, để không có hai bộ dim đè nhau.</summary>
        private int DropGridDimSets(DimRegion region)
        {
            if (DimGrids().Count == 0)
            {
                return 0;
            }

            DimSource source = ReadDimSource(region);
            var grids = new HashSet<long>();
            foreach (SectionSolid wall in source.Walls)
            {
                Vector2 center = DimRegionRules.ToWorld(wall.Centroid, region.Angle);
                foreach ((ObjectId id, PlacedGrid grid) in DimGrids())
                {
                    if (ViewRules.Contains(grid, GridRenderer.BubbleRadius(_base, grid), center))
                    {
                        grids.Add(id.Handle.Value);
                    }
                }
            }

            if (grids.Count == 0)
            {
                return 0;
            }

            int dropped = 0;
            foreach (var old in ViewReader.All(_tr, _db).DimSets.Where(s => grids.Contains(s.Set.GridHandle)))
            {
                if (!old.Id.IsErased && _tr.GetObject(old.Id, OpenMode.ForRead) is BlockReference reference)
                {
                    DropAnnotation(reference, old.Set, true);
                    dropped++;
                }
            }

            return dropped;
        }

        private static bool HasXData(DBObject obj, string app)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(app))
            {
                return data != null;
            }
        }

        private static void ClearXData(Entity entity, string app)
        {
            using (var buffer = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, app)))
            {
                entity.XData = buffer; // chỉ tên ứng dụng = gỡ XData của ứng dụng đó
            }
        }
    }
}
