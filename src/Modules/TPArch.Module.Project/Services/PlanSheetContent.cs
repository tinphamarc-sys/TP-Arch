using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel khung tên cho các khung của module Công trình (B6b + B6c): khung của bộ triển khai → <see cref="DeploySheetContent"/>; khung có hình chính là mặt bằng
    /// tầng → <see cref="PlanSheetContent"/>. Khác → null (module Bộ bản vẽ tự đổi khung).
    /// </summary>
    internal sealed class ProjectSheetContent : ISheetContent
    {
        private readonly DeploySheetContent _deploy = new DeploySheetContent();
        private readonly PlanSheetContent _plan = new PlanSheetContent();

        public SheetContentInfo? Describe(long sheetHandle) => _deploy.Describe(sheetHandle) ?? _plan.Describe(sheetHandle);

        public SheetContentResult? Apply(long sheetHandle, string paper, bool landscape, double scale, bool auto) =>
            _deploy.Apply(sheetHandle, paper, landscape, scale, auto) ?? _plan.Apply(sheetHandle, paper, landscape, scale);
    }

    /// <summary>
    /// Khung có hình chính là MẶT BẰNG TẦNG (B6c1, người dùng chốt 17/11 câu 1, 4, 5): tỷ lệ khung = tỷ lệ của tầng — đổi ở bảng nhỏ → tầng mang tỷ lệ mới, chú thích của
    /// tầng (tên bản vẽ, bóng trục, cos, dim / tag tự động) vẽ lại, khung đổi cỡ quanh tâm mặt bằng. Không có ô "Tự"; hình không vừa khổ → dòng nhắc vàng, không tự đổi.
    /// </summary>
    internal sealed class PlanSheetContent
    {
        private const string PartnerEdits = "khung tên có sửa chưa đồng bộ — chạy TPA_SHEET_SYNC trước rồi đổi lại";

        public SheetContentInfo? Describe(long sheetHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return null;
            }

            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            return doc.ReadOnly(tr =>
            {
                Hit? hit = Find(tr, doc.Database, project, settings, sheetHandle, null);
                if (hit is null)
                {
                    return null;
                }

                SheetViewCandidate main = hit.Main;
                return new SheetContentInfo
                {
                    Title = Title(project, hit.View.LevelId),
                    CanAuto = false,
                    Scale = hit.Scale, // tỷ lệ TẦNG (không phải số ghi trên khung) — đổi khổ không lặng lẽ đổi tỷ lệ tầng
                    Hint = LevelScales.FitHint(main.Max.X - main.Min.X, main.Max.Y - main.Min.Y, hit.Frame.Paper, hit.Frame.Landscape, hit.Scale),
                };
            });
        }

        public SheetContentResult? Apply(long sheetHandle, string paper, bool landscape, double scale)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (doc is null || sheetHandle == 0 || service is null || !(scale > 0))
            {
                return null;
            }

            Database db = doc.Database;
            ProjectModel project = service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            (Hit? hit, bool pending) = doc.ReadOnly(tr =>
            {
                Hit? found = Find(tr, db, project, settings, sheetHandle, null);
                bool edits = found != null && tr.GetObject(found.FrameId, OpenMode.ForRead) is BlockReference frame && ToolBlocks.HasPendingEdits(tr, frame);
                return (found, edits);
            });
            BuildingLevel? level = hit is null ? null : project.Levels.FirstOrDefault(l => l.Id == hit.View.LevelId);
            if (hit is null || level is null)
            {
                return null; // không phải khung mặt bằng tầng → module Bộ bản vẽ tự đổi khung
            }

            string title = Title(project, level.Id);
            if (pending)
            {
                return new SheetContentResult { Message = title + ": " + PartnerEdits, Warning = true }; // không đổi tầng nửa chừng (ADR-0011 nguyên tắc 4)
            }

            string normalized = SheetPapers.Normalize(paper);
            if (normalized.Length == 0)
            {
                normalized = RoomDeploy.DefaultPaper;
            }

            var warnings = new List<string>();
            if (Math.Abs(hit.Scale - scale) > 1e-9)
            {
                // Tầng đổi tỷ lệ → lưới + tên bản vẽ + cos + dim / tag của tầng vẽ lại (một lệnh = một bước UNDO).
                level.Scale = scale;
                ViewUpdater.Prepare(db, project, warnings);
                db.Run(tr =>
                {
                    ProjectService.Write(tr, db, project);
                    LevelScaleFollowers.Redraw(tr, db, settings, level.Id, warnings); // hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng của tầng (B6c2) — trước khi chép khung nhìn
                    ViewUpdater.UpdateAll(tr, db, project, settings, warnings);
                });
                DeploySheetSync.Sync(db); // ⟳ vẽ lại cả bộ triển khai → khung của bộ đi theo (B6b)
                if (service.Pending?.Levels.FirstOrDefault(l => l.Id == level.Id) is BuildingLevel draft)
                {
                    draft.Scale = scale; // bản nháp trên tab (Lưu sau đó vẫn lấy tỷ lệ đã lưu — LevelScales.KeepStored)
                }

                service.RaiseChanged();
            }

            // Khung đổi cỡ quanh tâm mặt bằng (đọc lại: bóng trục / tên / dim đã theo tỷ lệ mới).
            Hit? after = doc.ReadOnly(tr => Find(tr, db, project, settings, sheetHandle, hit.ViewId));
            string note = string.Empty;
            bool moved = false;
            if (after != null && ProjectRuntime.Host?.GetService<ISheetPlacer>() is ISheetPlacer placer)
            {
                SheetViewCandidate main = after.Main;
                Vector2 corner = SheetViews.CornerAround(main, normalized, landscape, scale);
                moved = placer.UpdateSheet(sheetHandle, normalized, landscape, scale, corner.X, corner.Y);
                note = LevelScales.FitHint(main.Max.X - main.Min.X, main.Max.Y - main.Min.Y, normalized, landscape, scale);
            }

            bool sameFrame = after != null && string.Equals(after.Frame.Paper, normalized, StringComparison.OrdinalIgnoreCase) && after.Frame.Landscape == landscape
                && Math.Abs(after.Frame.Scale - scale) < 1e-9;
            if (!moved && !sameFrame)
            {
                note = "khung chưa đổi (" + PartnerEdits + ")";
            }

            if (note.Length == 0)
            {
                note = warnings.Distinct().FirstOrDefault() ?? string.Empty;
            }

            string text = $"{title} → {normalized} {(landscape ? "ngang" : "dọc")} 1:{scale.ToString("0.##", CultureInfo.InvariantCulture)}";
            string tail = note.Length > 0 ? ", " + char.ToLower(note[0], CultureInfo.CurrentCulture) + note.Substring(1) : string.Empty;
            return new SheetContentResult { Message = text + tail, Warning = note.Length > 0 };
        }

        /// <summary>Khung + mặt bằng chính của khung.</summary>
        private sealed class Hit
        {
            public Hit(ObjectId frameId, SheetFrame frame, SheetViewCandidate main, PlanView view, double scale)
            {
                FrameId = frameId;
                Frame = frame;
                Main = main;
                View = view;
                Scale = scale;
            }

            public ObjectId FrameId { get; }

            public SheetFrame Frame { get; }

            public SheetViewCandidate Main { get; }

            public PlanView View { get; }

            /// <summary>Tỷ lệ thật của mặt bằng (tầng → ghi riêng trên khung mặt bằng cũ → Cài đặt).</summary>
            public double Scale { get; }

            public string ViewId => View.Id;
        }

        /// <summary>
        /// Khung + mặt bằng chính của khung khi hình chính là mặt bằng tầng. <paramref name="viewId"/> ≠ null → chỉ nhận mặt bằng đó (đọc lại sau khi vẽ lại — khung bao
        /// mặt bằng đã lớn / nhỏ theo tỷ lệ mới nên không tra lại theo tâm).
        /// </summary>
        private static Hit? Find(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, long sheetHandle, string? viewId)
        {
            if (!db.TryGetObjectId(new Handle(sheetHandle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                || reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!SheetStorage.IsSheet(envelope))
            {
                return null;
            }

            SheetFrame frame = SheetStorage.Sheets.Unwrap(envelope!);
            ViewSet set = ViewReader.All(tr, db);
            Dictionary<string, PlanView> views = set.Plans.Select(p => p.View).Where(v => !string.IsNullOrEmpty(v.Id)).GroupBy(v => v.Id)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            List<SheetViewCandidate> plans = Candidates(tr, db, set, settings);
            SheetViewCandidate? main;
            if (viewId != null)
            {
                main = plans.FirstOrDefault(p => p.Id == viewId);
            }
            else
            {
                (double w, double h) = SheetRules.Size(frame);
                var min = new Vector2(reference.Position.X, reference.Position.Y);
                main = SheetViews.Main(min, min + new Vector2(w, h), plans);
            }

            if (main is null || main.Kind != SheetViewKinds.Plan || !views.TryGetValue(main.Id, out PlanView? view))
            {
                return null;
            }

            return new Hit(id, frame, main, view, LevelScales.Plan(project, settings, view.LevelId, view.Scale));
        }

        /// <summary>
        /// Mặt bằng tầng trên Model (Id = mã khung mặt bằng): khung bao lưới (cả bóng trục, theo tỷ lệ của lưới) + tên bản vẽ + bộ dim / tag bám lưới — để khung bọc đủ
        /// và câu nhắc "không vừa" tính cả tên.
        /// </summary>
        private static List<SheetViewCandidate> Candidates(Transaction tr, Database db, ViewSet set, ProjectSettings settings)
        {
            var result = new List<SheetViewCandidate>();
            foreach ((ObjectId titleId, PlanView view) in set.Plans)
            {
                if (string.IsNullOrEmpty(view.LevelId) || view.GridHandle == 0 || !db.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) || gridId.IsErased
                    || !(GridReader.TryRead(tr, tr.GetObject(gridId, OpenMode.ForRead)) is PlacedGrid placed))
                {
                    continue;
                }

                (Vector2 lo, Vector2 hi) = ViewRules.GridBounds(placed.System, GridRenderer.BubbleRadius(settings, placed));
                var points = new[] { lo, new Vector2(hi.X, lo.Y), hi, new Vector2(lo.X, hi.Y) }
                    .Select(p => ViewRendererMath.ToWorld(p, placed.Origin, placed.Angle)).ToList();
                foreach (ObjectId extra in new[] { titleId }.Concat(set.DimSets.Concat(set.TagSets).Where(s => s.Set.GridHandle == view.GridHandle).Select(s => s.Id)))
                {
                    if (Extents(tr, extra) is (Vector2 a, Vector2 b))
                    {
                        points.Add(a);
                        points.Add(b);
                    }
                }

                result.Add(new SheetViewCandidate(SheetViewKinds.Plan, view.Id,
                    new Vector2(points.Min(c => c.X), points.Min(c => c.Y)), new Vector2(points.Max(c => c.X), points.Max(c => c.Y))));
            }

            return result;
        }

        private static (Vector2, Vector2)? Extents(Transaction tr, ObjectId id)
        {
            try
            {
                if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    return null;
                }

                Autodesk.AutoCAD.DatabaseServices.Extents3d box = entity.GeometricExtents;
                return (new Vector2(box.MinPoint.X, box.MinPoint.Y), new Vector2(box.MaxPoint.X, box.MaxPoint.Y));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // block rỗng (bộ tag chỉ là neo) — không có khung bao
            }
        }

        private static string Title(ProjectModel project, string levelId)
        {
            string name = project.Levels.FirstOrDefault(l => l.Id == levelId)?.Name ?? string.Empty;
            return name.Length > 0 ? "Mặt bằng " + name : "Mặt bằng tầng";
        }
    }
}
