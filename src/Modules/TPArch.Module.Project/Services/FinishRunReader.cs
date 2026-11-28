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
                if (views.Count == 0)
                {
                    continue;
                }

                string layer = FinishLayerName(role);
                List<RoomRun>? current = skirting ? world.SkirtingRuns : world.CorniceRuns;
                foreach (DeployViewShift view in views)
                {
                    if (!HadFinishLines(deploy, view.Key, layer))
                    {
                        continue; // vừa bật, tool chưa vẽ nét nào → chưa có gì để đọc (không phải "đã xóa hết len")
                    }

                    (List<IReadOnlyList<Vector2>> lines, List<ObjectId> ids) = FinishLinesIn(deploy, view, layer, source, ccwWorld);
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

            if (!changed || !write)
            {
                return changed;
            }

            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            string error = "thiếu module Nội thất";
            if (rooms is null || !rooms.SaveRoom(world, out error))
            {
                Warnings.Add("Chưa ghi được len / phào vào phòng: " + error);
                return false;
            }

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

        /// <summary>Lần vẽ trước tool đã vẽ nét len / phào (layer <paramref name="layer"/>) ở hình <paramref name="view"/> — kể cả nét đã bị xóa (handle còn trong bộ).</summary>
        private bool HadFinishLines(RoomDeploy deploy, string view, string layer)
        {
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && _tr.GetObject(id, OpenMode.ForRead, true, true) is Curve curve
                    && string.Equals(curve.Layer, layer, StringComparison.OrdinalIgnoreCase)
                    && DeployRepresentation.Read(curve) is DeployTag tag && tag.SourceKind == DeployParts.WallFinish && tag.View == view)
                {
                    return true;
                }
            }

            return false;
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
            var lines = new List<IReadOnlyList<Vector2>>();
            var ids = new List<ObjectId>();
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
                if (id.IsErased || !(id.ObjectClass.DxfName == "LWPOLYLINE" || id.ObjectClass.DxfName == "LINE")
                    || !(_tr.GetObject(id, OpenMode.ForRead) is Curve curve) || !string.Equals(curve.Layer, layer, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Nét của bộ khác / hình khác (thẻ nguồn) → không phải của hình này.
                if (DeployRepresentation.Read(curve) is DeployTag tag && (tag.DeployId != deploy.Id || tag.View != view.Key))
                {
                    continue;
                }

                List<Vector2> points = curve is Polyline polyline
                    ? Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint2dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList()
                    : new List<Vector2> { new Vector2(((Line)curve).StartPoint.X, ((Line)curve).StartPoint.Y), new Vector2(((Line)curve).EndPoint.X, ((Line)curve).EndPoint.Y) };
                if (curve is Polyline closed && closed.Closed && points.Count > 2)
                {
                    points.Add(points[0]);
                }

                if (points.Count < 2 || points.All(p => p.X < minX || p.X > maxX || p.Y < minY || p.Y > maxY))
                {
                    continue;
                }

                lines.Add(points.Select(ToWorld).ToList());
                ids.Add(id);
            }

            return (lines, ids);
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
