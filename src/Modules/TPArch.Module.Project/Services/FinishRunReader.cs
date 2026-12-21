using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đọc lại nét len / phào trên MẶT BẰNG triển khai (spec deploy-components "Len / phào tùy chỉnh" — người dùng chốt 5 câu 28/11): hình nào đang bật nét len / phào (panel viền)
    /// → mọi polyline / line trên layer len / phào nằm trong hình đó (nét tool đã sửa bằng BREAK / TRIM / grip, nét người dùng tự vẽ) đổi ngược về toạ độ phòng → chiếu lên cạnh
    /// phòng (<see cref="FinishRuns.FromLines"/>) → khác dữ liệu phòng thì ghi phòng (dịch vụ phòng) và xóa các nét đã nhận (bộ vẽ lại polyline mới theo dữ liệu).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Layer của vai trò nét trần (tạo nếu chưa có) — nút "Vẽ trần" đặt làm layer hiện hành.</summary>
        internal ObjectId CeilingLayer(string role) => DeployLayer(role);

        /// <summary>Nét người dùng vẽ còn lại trên 3 layer trần ở các mặt bằng đang hiện nét trần của bộ, sau khi cập nhật (không có thẻ nguồn = tool chưa nhận). Chỉ đọc.</summary>
        internal HashSet<ObjectId> UnreadCeilingLines(RoomDeploy deploy, RoomDeploySource source)
        {
            var result = new HashSet<ObjectId>();
            List<Vector2> room = FinishRuns.CounterClockwise(source.Room.Points.ToList());
            foreach (DeployViewShift view in deploy.ViewShifts.Where(v => v.Drawn && v.Magnify > 0 && DeployPartReader.IsPlanView(deploy, v.Key)
                && RoomDeployRules.CeilingLinesShown(deploy, v.Key, source.Input.CeilingPlanIds.Contains(v.Key))))
            {
                foreach (string role in new[] { DeployLayers.CeilingStep, DeployLayers.CeilingCurtain, DeployLayers.CeilingLed })
                {
                    result.UnionWith(CurvesIn(deploy, view, FinishLayerName(role), source, room)
                        .Where(c => DeployRepresentation.Read((Entity)_tr.GetObject(c.Id, OpenMode.ForRead)) is null).Select(c => c.Id));
                }
            }

            return result;
        }

        /// <summary>Tên layer của vai trò len / phào (bảng ⚙ Tiêu chuẩn; chưa có dòng → A_Len / A_Phao).</summary>
        private string FinishLayerName(string role) =>
            DeployLayers.SettingsLayerFor(role) is string id && _settings.FindLayer(id) is LayerDefinition standard ? standard.Layer : DeployLayers.For(role).Name;

        /// <summary>
        /// Nét len / phào của bộ khác dữ liệu phòng? <paramref name="write"/> = ghi phòng + xóa nét đã nhận (trong lệnh vẽ lại); false = chỉ dò (bộ theo dõi). true = có đổi.
        /// </summary>
        internal bool AdoptFinishRuns(RoomDeploy deploy, RoomDeploySource source, bool write)
        {
            bool changed = false;
            Room world = source.Room.Clone();
            List<Vector2> ccwWorld = FinishRuns.CounterClockwise(world.Points.ToList());
            Func<int, double> insets = RoomDeployRules.FinishInsets(source.Input, ccwWorld.Select(source.ToModel).ToList());
            var consumed = new List<ObjectId>();
            foreach ((string part, string role, double offset, bool skirting) in new[]
            {
                (RoomDeployRules.SkirtingLinePart, DeployLayers.Skirting, FinishRuns.SkirtingOffset, true),
                (RoomDeployRules.CorniceLinePart, DeployLayers.Cornice, FinishRuns.CorniceOffset, false),
            })
            {
                List<DeployViewShift> views = deploy.ViewShifts.Where(v => v.Drawn && v.Magnify > 0 && deploy.PartShown(v.Key, part)).ToList();
                if (views.Count == 0 || (!skirting && source.Input?.Moldings.Count > 0)) // phòng có chỉ trần Phòng: chỉ thay phào (CT3) — không đọc nét phào
                {
                    continue;
                }

                string layer = FinishLayerName(role);
                List<RoomRun>? current = skirting ? world.SkirtingRuns : world.CorniceRuns;
                foreach (DeployViewShift view in views)
                {
                    if (!HadFinishLines(deploy, view.Key, layer, DeployParts.WallFinish))
                    {
                        continue; // vừa bật, tool chưa vẽ nét nào → chưa có gì để đọc (không phải "đã xóa hết len")
                    }

                    (List<IReadOnlyList<Vector2>> lines, List<ObjectId> ids) = FinishLinesIn(deploy, view, layer, source, ccwWorld);
                    if (!ToolLinesTouched(deploy, view.Key, layer, DeployParts.WallFinish, ids))
                    {
                        continue; // nét tool còn nguyên → dữ liệu phòng là nguồn (vừa đổi ở mini panel thì không bị nét cũ đè lại)
                    }

                    List<RoomRun> runs = FinishRuns.FromLines(ccwWorld, lines, insets, offset);
                    if (FinishRuns.SameCover(ccwWorld, runs, current, skirting ? WorldOpenings(source) : null))
                    {
                        continue;
                    }

                    changed = true;
                    if (!write)
                    {
                        return true;
                    }

                    if (skirting)
                    {
                        world.SkirtingRuns = runs;
                    }
                    else
                    {
                        world.CorniceRuns = runs;
                    }

                    consumed.AddRange(ids);
                    break; // một hình là đủ (hình khác đang bật cũng vẽ lại theo dữ liệu mới)
                }
            }

            if (changed && !write)
            {
                return true;
            }

            changed |= AdoptCeilingLines(deploy, source, world, ccwWorld, insets, consumed, write);
            if (!changed || !write)
            {
                return changed;
            }

            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            string error = "thiếu module Nội thất";
            if (rooms is null || !rooms.SaveRoom(world, out error))
            {
                Warnings.Add("Chưa ghi được len / phào / trần vào phòng: " + error);
                return false;
            }

            ForgetModel(); // phòng vừa ghi: bộ sau trong cùng lượt đọc lại phòng mới

            foreach (ObjectId id in consumed.Distinct())
            {
                if (!id.IsErased && _tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity entity)
                {
                    entity.Erase(); // đã thành dữ liệu phòng — bộ vẽ lại polyline theo dữ liệu (không nét trùng)
                }
            }

            deploy.Handles = deploy.Handles.Where(h => !consumed.Any(c => c.Handle.Value == h)).ToList();
            return true;
        }

        /// <summary>
        /// Nét trần nâng cao trên mặt bằng (spec deploy-components "Trần nâng cao" câu 1): hình đang hiện nét trần → polyline KÍN trên layer giật cấp = vùng giật cấp (giữ cao / hắt
        /// của vùng cũ gần nhất), nét trên layer khe rèm = đoạn khe (chiếu lên cạnh phòng như len), nét trên layer LED = khe LED. Khác dữ liệu → đổi <paramref name="world"/> +
        /// nhận các nét (bộ vẽ lại theo dữ liệu). Hình chưa từng vẽ nét trên layer đó mà phòng đã có dữ liệu → bỏ qua (vừa bật, không phải "đã xóa hết").
        /// </summary>
        private bool AdoptCeilingLines(RoomDeploy deploy, RoomDeploySource source, Room world, List<Vector2> ccwWorld, Func<int, double> insets, List<ObjectId> consumed, bool write)
        {
            if (world.NoCeiling)
            {
                return false;
            }

            bool changed = false;
            List<DeployViewShift> views = deploy.ViewShifts.Where(v => v.Drawn && v.Magnify > 0 && DeployPartReader.IsPlanView(deploy, v.Key)
                && RoomDeployRules.CeilingLinesShown(deploy, v.Key, source.Input.CeilingPlanIds.Contains(v.Key))).ToList();
            string stepLayer = FinishLayerName(DeployLayers.CeilingStep);
            string curtainLayer = FinishLayerName(DeployLayers.CeilingCurtain);
            string ledLayer = FinishLayerName(DeployLayers.CeilingLed);
            bool zonesDone = false, curtainDone = false, ledDone = false;
            foreach (DeployViewShift view in views)
            {
                if (!zonesDone && (HadFinishLines(deploy, view.Key, stepLayer, DeployParts.CeilingPlan) || (world.CeilingZones?.Count ?? 0) == 0))
                {
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> curves = CurvesIn(deploy, view, stepLayer, source, ccwWorld);
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> loops = curves.Where(c => c.Closed && c.Points.Count >= 3).ToList();

                    // Cạnh rời (tool tách polyline để sửa bằng dim ảo, hoặc nét người dùng vẽ) → ghép thành vòng kín (29/11 "Sửa nét trần bằng dim ảo": bỏ chọn = ghép lại).
                    (List<List<Vector2>> joined, List<ObjectId> joinedIds) = JoinLoose(curves.Where(c => !c.Closed).ToList(), CeilingEditRules.LedJoinGap, closedOnly: true);
                    List<CeilingZone> zones = CeilingRules.FromPolygons(world.CeilingZones, loops.Select(c => (IReadOnlyList<Vector2>)c.Points).Concat(joined),
                        loops.Select(c => CeilingDrawSession.RaiseOf(c.Id)).ToList()); // cao gõ lúc vẽ bằng nút Giật cấp
                    if (ToolLinesTouched(deploy, view.Key, stepLayer, DeployParts.CeilingPlan, curves.Select(c => c.Id))
                        && (joinedIds.Count > 0 || !CeilingRules.SameZones(zones, world.CeilingZones)))
                    {
                        changed = zonesDone = true;
                        if (!write)
                        {
                            return true;
                        }

                        world.CeilingZones = zones.Count > 0 ? zones : null;
                        consumed.AddRange(loops.Select(c => c.Id).Concat(joinedIds)); // cạnh rời đã ghép → xóa, bộ vẽ lại polyline kín
                    }
                }

                if (!curtainDone && (HadFinishLines(deploy, view.Key, curtainLayer, DeployParts.CeilingPlan) || ((world.CurtainRuns?.Count ?? 0) == 0 && (world.CurtainSlots?.Count ?? 0) == 0)))
                {
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> curves = CurvesIn(deploy, view, curtainLayer, source, ccwWorld);

                    // Khung KÍN = khe rèm vẽ tay (spec "Vẽ nét trần bằng PLINE" câu 4); nét mở = đoạn khe theo cạnh tường (nút "+" của panel). Khung chiếm gần hết phòng
                    // là vòng khe theo cạnh khi mọi tường có khe → coi như nét theo cạnh.
                    double roomArea = Math.Abs(Polyline2.SignedArea(ccwWorld));
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> boxes = curves.Where(c => c.Closed && c.Points.Count >= 3 && Math.Abs(Polyline2.SignedArea(c.Points)) < roomArea * 0.6).ToList();
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> edgeLines = curves.Where(c => !boxes.Any(b => b.Id == c.Id)).ToList();
                    List<CeilingLine> slots = boxes.Select(c => new CeilingLine(c.Points)).ToList();
                    List<RoomRun> runs = FinishRuns.FromLines(ccwWorld, edgeLines.Select(c => (IReadOnlyList<Vector2>)Closed(c)), insets, CeilingRules.CurtainWidth(world));
                    if (ToolLinesTouched(deploy, view.Key, curtainLayer, DeployParts.CeilingPlan, curves.Select(c => c.Id)) // 29/11 đổi rộng khe rèm: nét cũ không đọc đè
                        && (!FinishRuns.SameCover(ccwWorld, runs, world.CurtainRuns ?? new List<RoomRun>(), null) || !CeilingRules.SameLines(slots, world.CurtainSlots)))
                    {
                        changed = curtainDone = true;
                        if (!write)
                        {
                            return true;
                        }

                        world.CurtainRuns = runs.Count > 0 ? runs : null;
                        world.CurtainSlots = slots.Count > 0 ? slots : null;
                        // Chỉ xóa nét đã nhận (khung kín + nét sát tường); nét mở xa tường giữ lại để người dùng thấy và được báo.
                        consumed.AddRange(boxes.Select(c => c.Id).Concat(edgeLines.Where(c => FinishRuns.FromLines(ccwWorld, new[] { (IReadOnlyList<Vector2>)Closed(c) }, insets, CeilingRules.CurtainWidth(world)).Count > 0).Select(c => c.Id)));
                    }
                }

                if (!ledDone && (HadFinishLines(deploy, view.Key, ledLayer, DeployParts.CeilingPlan) || (world.LedLines?.Count ?? 0) == 0))
                {
                    // Khe LED chỉ nhận nét có đoạn nằm trong phòng (layer LED dùng cho việc khác ngoài phòng không bị lấy).
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> curves = CurvesIn(deploy, view, ledLayer, source, ccwWorld)
                        .Where(c => Polyline2.Segments(Closed(c), false).Any(s => PolygonClip.Contains(ccwWorld, s.PointAt(0.5)))).ToList();
                    // Đoạn LINE rời (khe LED tool tách để sửa bằng dim ảo) → ghép lại thành khe liền; polyline giữ nguyên từng khe.
                    List<(List<Vector2> Points, bool Closed, ObjectId Id)> pieces = curves.Where(c => IsLine(c.Id)).ToList();
                    (List<List<Vector2>> chains, _) = JoinLoose(pieces, CeilingEditRules.LedJoinGap, closedOnly: false);
                    List<CeilingLine> lines = curves.Where(c => !IsLine(c.Id)).Select(c => new CeilingLine(Closed(c))).Concat(chains.Select(c => new CeilingLine(c))).ToList();
                    if (ToolLinesTouched(deploy, view.Key, ledLayer, DeployParts.CeilingPlan, curves.Select(c => c.Id))
                        && (pieces.Count > 0 || !CeilingRules.SameLines(lines, world.LedLines)))
                    {
                        changed = ledDone = true;
                        if (!write)
                        {
                            return true;
                        }

                        world.LedLines = lines.Count > 0 ? lines : null;
                        consumed.AddRange(curves.Select(c => c.Id));
                    }
                }
            }

            return changed;
        }

        private static bool IsLine(ObjectId id) => id.ObjectClass.DxfName == "LINE" || id.ObjectClass.DxfName == "ARC"; // nét rời cần ghép

        /// <summary>
        /// Ghép các nét MỞ (cạnh rời) thành chuỗi (Core <see cref="CeilingEditRules.Join"/>): <paramref name="closedOnly"/> = chỉ lấy vòng kín (vùng giật cấp; nét lẻ không khép thì để
        /// nguyên, không nhận); chuỗi kín của khe trả điểm đầu lặp ở cuối. Trả các chuỗi + mã nét đã dùng.
        /// </summary>
        private static (List<List<Vector2>> Chains, List<ObjectId> Used) JoinLoose(List<(List<Vector2> Points, bool Closed, ObjectId Id)> open, double gap, bool closedOnly)
        {
            var segments = new List<Segment2>();
            var owners = new List<ObjectId>();
            foreach ((List<Vector2> points, _, ObjectId id) in open)
            {
                foreach (Segment2 segment in CeilingEditRules.Explode(points, false))
                {
                    segments.Add(segment);
                    owners.Add(id);
                }
            }

            var chains = new List<List<Vector2>>();
            var used = new List<ObjectId>();
            foreach ((List<Vector2> points, bool closed, List<int> members) in CeilingEditRules.Join(segments, gap))
            {
                if (closedOnly && !closed)
                {
                    continue;
                }

                chains.Add(closed && !closedOnly ? points.Concat(new[] { points[0] }).ToList() : points);
                used.AddRange(members.Select(m => owners[m]));
            }

            return (chains, used.Distinct().ToList());
        }

        private static List<Vector2> Closed((List<Vector2> Points, bool Closed, ObjectId Id) curve) =>
            curve.Closed && curve.Points.Count > 2 ? curve.Points.Concat(new[] { curve.Points[0] }).ToList() : curve.Points;

        /// <summary>
        /// Người dùng đã đụng tới nét của layer <paramref name="layer"/> ở hình <paramref name="view"/>: nét tool (nguồn <paramref name="kind"/>) bị xóa / sửa (vân tay khác), hoặc
        /// có nét KHÔNG phải tool vẽ (<paramref name="found"/> — người dùng vẽ / chép thêm). Không đụng → dữ liệu phòng là nguồn chuẩn, không đọc lại (29/11: đổi rộng khe rèm ở
        /// mini panel bị nét cũ đọc đè → mất khe).
        /// </summary>
        private bool ToolLinesTouched(RoomDeploy deploy, string view, string layer, string kind, IEnumerable<ObjectId> found)
        {
            var tool = new HashSet<long>();
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || !(_tr.GetObject(id, OpenMode.ForRead, true, true) is Curve curve)
                    || !string.Equals(curve.Layer, layer, StringComparison.OrdinalIgnoreCase)
                    || !(DeployRepresentation.Read(curve) is DeployTag tag) || tag.SourceKind != kind || tag.View != view)
                {
                    continue;
                }

                if (id.IsErased || curve.IsErased || tag.Fingerprint != DeployRepresentation.Fingerprint(curve))
                {
                    return true;
                }

                tool.Add(handle);
            }

            return found.Any(id => !tool.Contains(id.Handle.Value));
        }

        /// <summary>Lần vẽ trước tool đã vẽ nét nguồn <paramref name="kind"/> (layer <paramref name="layer"/>) ở hình <paramref name="view"/> — kể cả nét đã bị xóa (handle còn trong bộ).</summary>
        private bool HadFinishLines(RoomDeploy deploy, string view, string layer, string kind)
        {
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && _tr.GetObject(id, OpenMode.ForRead, true, true) is Curve curve
                    && string.Equals(curve.Layer, layer, StringComparison.OrdinalIgnoreCase)
                    && DeployRepresentation.Read(curve) is DeployTag tag && tag.SourceKind == kind && tag.View == view)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Các mặt bằng đang vẽ của bộ (chính + kịch bản): khung phòng trên giấy (nới 1 m × hệ số phóng) + đổi điểm giấy → toạ độ thật (như <see cref="CurvesIn"/>) — lệnh hỏi điểm
        /// trên mặt bằng (vẽ khe LED, bấm mặt tường đặt khe rèm).
        /// </summary>
        internal List<(string View, List<Vector2> Box, Func<Vector2, Vector2> ToWorld)> PlanMappings(RoomDeploy deploy, RoomDeploySource source)
        {
            var result = new List<(string, List<Vector2>, Func<Vector2, Vector2>)>();
            List<Vector2> roomWorld = FinishRuns.CounterClockwise(source.Room.Points.ToList());
            foreach (DeployViewShift view in deploy.ViewShifts.Where(v => v.Drawn && v.Magnify > 0 && DeployPartReader.IsPlanView(deploy, v.Key)))
            {
                var model = new Vector2(view.ModelX, view.ModelY);
                Vector2 drawn = new Vector2(view.DrawnX, view.DrawnY) + ViewDrift(deploy, view.Key);
                double k = view.Magnify;
                List<Vector2> sheet = roomWorld.Select(w => drawn + ((source.ToModel(w) - model) * k)).ToList();
                List<Vector2> box = CeilingRules.Inset(sheet, -1000 * k) ?? sheet; // nới ra ngoài (bấm mặt tường)
                result.Add((view.Key, box, p => source.ToWorld(model + ((p - drawn) / k))));
            }

            return result;
        }

        /// <summary>
        /// Mặt hoàn thiện tường của phòng trên hình mặt bằng <paramref name="viewKey"/>, toạ độ GIẤY (đích dim ảo khi sửa nét trần — spec deploy-components "Sửa nét trần bằng
        /// dim ảo"); <c>Unit</c> = đơn vị giấy cho 1 mm thật (hệ số phóng hình); <c>TextHeight</c> = cao chữ dim theo tỷ lệ bộ. Cần nguồn bộ (đọc nặng) → người gọi lưu lại. Chỉ đọc.
        /// </summary>
        internal (List<Segment2> Walls, double Unit, double TextHeight)? CeilingEditWalls(RoomDeploy deploy, RoomDeploySource source, string viewKey)
        {
            DeployViewShift? view = deploy.ViewShifts.FirstOrDefault(v => v.Key == viewKey && v.Drawn && v.Magnify > 0);
            if (view is null)
            {
                return null;
            }

            var model = new Vector2(view.ModelX, view.ModelY);
            Vector2 drawn = new Vector2(view.DrawnX, view.DrawnY) + ViewDrift(deploy, view.Key);
            double k = view.Magnify;
            List<Vector2> ccwModel = FinishRuns.CounterClockwise(source.Room.Points.ToList()).Select(source.ToModel).ToList();
            List<Vector2> finish = CeilingRules.Inset(ccwModel, RoomDeployRules.FinishInsets(source.Input, ccwModel)) ?? ccwModel;
            double scale = deploy.Scale > 0 ? deploy.Scale : _settings.DrawingScale;
            return (CeilingEditRules.Explode(finish.Select(m => drawn + ((m - model) * k)).ToList(), true), k, _settings.PaperTextHeightMm * (scale > 0 ? scale : 50));
        }

        /// <summary>
        /// Nét trần tool vẽ ở hình <paramref name="viewKey"/> (giật cấp / khe rèm / LED — lấy từ danh sách nét của bộ, KHÔNG quét Model; bỏ nét đứt hắt) trừ <paramref name="exclude"/>,
        /// toạ độ giấy (chính toạ độ nét). Nhẹ — đọc mỗi lần bắt đầu sửa.
        /// </summary>
        internal List<Segment2> CeilingEditLines(RoomDeploy deploy, string viewKey, ObjectId exclude)
        {
            var layers = new HashSet<string>(new[] { DeployLayers.CeilingStep, DeployLayers.CeilingCurtain, DeployLayers.CeilingLed }.Select(FinishLayerName),
                StringComparer.OrdinalIgnoreCase);
            var result = new List<Segment2>();
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || id == exclude || id.ObjectClass.DxfName != "LWPOLYLINE"
                    || !(_tr.GetObject(id, OpenMode.ForRead) is Polyline polyline) || !layers.Contains(polyline.Layer)
                    || !(DeployRepresentation.Read(polyline) is DeployTag tag) || tag.SourceKind != DeployParts.CeilingPlan || tag.View != viewKey)
                {
                    continue;
                }

                List<Vector2> points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint2dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList();
                result.AddRange(CeilingEditRules.Explode(points, polyline.Closed));
            }

            return result;
        }

        /// <summary>Cửa của bộ theo toạ độ thật (cắt len ở cửa đi).</summary>
        private static List<RoomOpening> WorldOpenings(RoomDeploySource source) => source.Input.Openings.Select(o => o.Map(source.ToWorld)).ToList();

        /// <summary>
        /// Nét trên layer <paramref name="layer"/> nằm trong hình <paramref name="view"/> (khung phòng đổi sang toạ độ giấy + 1000 mm), đổi ngược về toạ độ thật:
        /// thật = ToWorld(gốc mô hình + (giấy − gốc hình − độ dời cả hình) / hệ số phóng).
        /// </summary>
        private (List<IReadOnlyList<Vector2>> Lines, List<ObjectId> Ids) FinishLinesIn(RoomDeploy deploy, DeployViewShift view, string layer, RoomDeploySource source,
            List<Vector2> roomWorld)
        {
            List<(List<Vector2> Points, bool Closed, ObjectId Id)> curves = CurvesIn(deploy, view, layer, source, roomWorld);
            return (curves.Select(c => (IReadOnlyList<Vector2>)Closed(c)).ToList(), curves.Select(c => c.Id).ToList());
        }

        /// <summary>Loại nét đọc được trên layer nét trần / len / phào — người dùng vẽ bằng lệnh CAD bất kỳ (REC, PLINE, LINE, ARC, CIRCLE, ELLIPSE, SPLINE).</summary>
        private static readonly HashSet<string> ReadableCurves = new HashSet<string>(StringComparer.Ordinal) { "LWPOLYLINE", "LINE", "ARC", "CIRCLE", "ELLIPSE", "SPLINE", "POLYLINE" };

        /// <summary>Điểm của nét (cung chia dây cung võng ≤ 0,5 — vẽ lại nhận ra cung thật bằng <see cref="ArcFit"/>) + kín hay không (kín: không lặp điểm đầu ở cuối).</summary>
        private static (List<Vector2> Points, bool Closed) CurvePoints(Curve curve)
        {
            var points = new List<Vector2>();
            bool closed = false;
            void Add(IEnumerable<Vector2> more)
            {
                foreach (Vector2 p in more)
                {
                    if (points.Count == 0 || points[points.Count - 1].DistanceTo(p) > 1e-6)
                    {
                        points.Add(p);
                    }
                }
            }

            static Vector2 P(Autodesk.AutoCAD.Geometry.Point3d p) => new Vector2(p.X, p.Y);

            switch (curve)
            {
                case Polyline polyline:
                {
                    int n = polyline.NumberOfVertices;
                    int segments = polyline.Closed ? n : n - 1;
                    for (int i = 0; i < segments; i++)
                    {
                        Autodesk.AutoCAD.Geometry.Point2d a = polyline.GetPoint2dAt(i);
                        Autodesk.AutoCAD.Geometry.Point2d b = polyline.GetPoint2dAt((i + 1) % n);
                        Add(ArcFit.Densify(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), polyline.GetBulgeAt(i)));
                    }

                    closed = polyline.Closed;
                    break;
                }

                case Circle circle:
                {
                    Vector2 center = P(circle.Center);
                    var east = new Vector2(circle.Radius, 0);
                    Add(ArcFit.Densify(center + east, center - east, 1));
                    Add(ArcFit.Densify(center - east, center + east, 1));
                    closed = true;
                    break;
                }

                case Line line:
                    Add(new[] { P(line.StartPoint), P(line.EndPoint) });
                    break;

                default:
                {
                    // ARC, ELLIPSE, SPLINE, polyline cũ: lấy điểm dọc chiều dài (mỗi ≤ 20 mm).
                    double length = curve.GetDistanceAtParameter(curve.EndParam);
                    int count = Math.Max(8, Math.Min(2000, (int)Math.Ceiling(length / 20)));
                    Add(Enumerable.Range(0, count + 1).Select(i => P(curve.GetPointAtDist(Math.Min(length, length * i / count)))));
                    closed = curve.Closed;
                    break;
                }
            }

            if (points.Count > 3 && points[0].DistanceTo(points[points.Count - 1]) < 1e-3)
            {
                points.RemoveAt(points.Count - 1); // kín bằng điểm cuối trùng điểm đầu
                closed = true;
            }

            return (points, closed && points.Count > 2);
        }

        /// <summary>Như <see cref="FinishLinesIn"/> nhưng giữ cờ kín (polyline kín: điểm đầu KHÔNG lặp ở cuối).</summary>
        private List<(List<Vector2> Points, bool Closed, ObjectId Id)> CurvesIn(RoomDeploy deploy, DeployViewShift view, string layer, RoomDeploySource source,
            List<Vector2> roomWorld)
        {
            var result = new List<(List<Vector2>, bool, ObjectId)>();
            var model = new Vector2(view.ModelX, view.ModelY);
            Vector2 drawn = new Vector2(view.DrawnX, view.DrawnY) + ViewDrift(deploy, view.Key);
            double k = view.Magnify;
            Vector2 ToSheet(Vector2 world) => drawn + ((source.ToModel(world) - model) * k);
            Vector2 ToWorld(Vector2 sheet) => source.ToWorld(model + ((sheet - drawn) / k));
            List<Vector2> box = roomWorld.Select(ToSheet).ToList();
            double margin = 1000 * k;
            double minX = box.Min(p => p.X) - margin, maxX = box.Max(p => p.X) + margin;
            double minY = box.Min(p => p.Y) - margin, maxY = box.Max(p => p.Y) + margin;
            var modelSpace = (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead);
            foreach (ObjectId id in modelSpace)
            {
                if (id.IsErased || !ReadableCurves.Contains(id.ObjectClass.DxfName)
                    || !(_tr.GetObject(id, OpenMode.ForRead) is Curve curve) || !string.Equals(curve.Layer, layer, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Nét của bộ khác / hình khác (thẻ nguồn) → không phải của hình này.
                if (DeployRepresentation.Read(curve) is DeployTag tag && (tag.DeployId != deploy.Id || tag.View != view.Key))
                {
                    continue;
                }

                (List<Vector2> points, bool isClosed) = CurvePoints(curve);

                if (points.Count < 2 || points.All(p => p.X < minX || p.X > maxX || p.Y < minY || p.Y > maxY))
                {
                    continue;
                }

                result.Add((points.Select(ToWorld).ToList(), isClosed, id));
            }

            return result;
        }

        /// <summary>
        /// Độ dời cả hình (người dùng MOVE nguyên mặt bằng, chưa đồng bộ): độ lệch hiện tại − điểm mốc lúc vẽ của các nét KHÁC (không phải len / phào) cùng hình — đa số trùng nhau
        /// thì lấy, không thì 0.
        /// </summary>
        private Vector2 ViewDrift(RoomDeploy deploy, string viewKey)
        {
            var deltas = new List<Vector2>();
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.View == viewKey && tag.SourceKind != DeployParts.WallFinish
                    && tag.Ref is Vector2 at && Movable(entity) && RefPoint(entity) is Vector2 now)
                {
                    deltas.Add(now - at);
                }
            }

            if (deltas.Count == 0)
            {
                return new Vector2(0, 0);
            }

            Vector2 best = deltas.OrderByDescending(d => deltas.Count(o => o.DistanceTo(d) < 1)).First();
            return deltas.Count(o => o.DistanceTo(best) < 1) * 2 > deltas.Count ? best : new Vector2(0, 0);
        }
    }
}
