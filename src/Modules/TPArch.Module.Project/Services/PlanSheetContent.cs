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
    /// tầng / bản vẽ kịch bản / mặt cắt công trình → <see cref="PlanSheetContent"/>. Khác → null (module Bộ bản vẽ tự đổi khung).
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
    /// Khung có hình chính là MẶT BẰNG TẦNG (B6c1) hoặc BẢN VẼ KỊCH BẢN (B6c3) — người dùng chốt 17/11 câu 1, 2, 4, 5:
    /// <list type="bullet">
    /// <item>mặt bằng tầng: tỷ lệ khung = tỷ lệ của tầng — đổi → tầng mang tỷ lệ mới, chú thích của tầng vẽ lại;</item>
    /// <item>kịch bản: tỷ lệ khung = tỷ lệ riêng của kịch bản (chưa đặt = tỷ lệ tầng) — đổi → chú thích trong bản chép phóng / thu, tầng gốc không đổi;</item>
    /// <item>mặt cắt / mặt đứng công trình (B6c3b): tỷ lệ riêng của mặt cắt (chưa đặt = Cài đặt) — đổi → chữ / dim / bóng trục / cos vẽ lại, cấu kiện giữ cỡ thật.</item>
    /// </list>
    /// Khung đổi cỡ quanh tâm hình chính. Không có ô "Tự"; hình không vừa khổ → dòng nhắc vàng, không tự đổi.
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
                    Title = hit.Title,
                    CanAuto = false,
                    Scale = hit.Scale, // tỷ lệ của HÌNH (tầng / kịch bản — không phải số ghi trên khung): đổi khổ không lặng lẽ đổi tỷ lệ hình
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
            (Hit? hit, bool pending, bool sectionPending) = doc.ReadOnly(tr =>
            {
                Hit? found = Find(tr, db, project, settings, sheetHandle, null);
                bool edits = found != null && tr.GetObject(found.FrameId, OpenMode.ForRead) is BlockReference frame && ToolBlocks.HasPendingEdits(tr, frame);
                bool section = found?.Section != null && tr.GetObject(found.ViewObjectId, OpenMode.ForRead) is BlockReference sectionRef
                    && (ViewUpdater.HasPendingText(tr, sectionRef) || ViewUpdater.HasPendingTilt(tr, sectionRef)); // tên / tỷ lệ mặt cắt sửa chưa quét → không đè
                return (found, edits, section);
            });
            BuildingLevel? level = hit is null ? null : project.Levels.FirstOrDefault(l => l.Id == hit.LevelId);
            if (hit is null || (hit.Plan != null && level is null))
            {
                return null; // không phải khung mặt bằng tầng / kịch bản / mặt cắt → module Bộ bản vẽ tự đổi khung
            }

            if (pending || sectionPending)
            {
                string why = pending ? PartnerEdits : "mặt cắt có sửa chưa đồng bộ — chạy TPA_SYMBOL_SYNC trước rồi đổi lại";
                return new SheetContentResult { Message = hit.Title + ": " + why, Warning = true }; // không đổi hình nửa chừng (ADR-0011 nguyên tắc 4)
            }

            string normalized = SheetPapers.Normalize(paper);
            if (normalized.Length == 0)
            {
                normalized = RoomDeploy.DefaultPaper;
            }

            var warnings = new List<string>();
            if (Math.Abs(hit.Scale - scale) > 1e-9)
            {
                ViewUpdater.Prepare(db, project, warnings);
                if (hit.Plan != null)
                {
                    // Tầng đổi tỷ lệ → lưới + tên bản vẽ + cos + dim / tag của tầng vẽ lại (một lệnh = một bước UNDO).
                    level!.Scale = scale;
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
                else if (hit.Section != null)
                {
                    // Mặt cắt / mặt đứng đổi tỷ lệ riêng (B6c3b): chữ / dim / bóng trục / cos của khung vẽ lại; bằng Cài đặt → bỏ giá trị riêng (theo Cài đặt về sau).
                    SectionView view = hit.Section;
                    view.Scale = SectionRules.OwnScale(scale, LevelScales.Default(settings));
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        renderer.UpdateSection((BlockReference)tr.GetObject(hit.ViewObjectId, OpenMode.ForWrite), view);
                        warnings.AddRange(renderer.Warnings);
                    });
                }
                else
                {
                    // Kịch bản đổi tỷ lệ riêng (B6c3): bằng tỷ lệ tầng → bỏ giá trị riêng (theo tầng về sau); tầng gốc không đổi.
                    ScenarioView view = hit.Scenario!;
                    view.Scale = Math.Abs(scale - hit.LevelScale) < 1e-9 ? 0 : scale;
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        renderer.UpdateScenario((BlockReference)tr.GetObject(hit.ViewObjectId, OpenMode.ForWrite), view,
                            ScenarioRules.Find(ViewTemplateStore.Read(tr, db, out _), view.TemplateId));
                        warnings.AddRange(renderer.Warnings);
                    });
                }
            }

            // Khung đổi cỡ quanh tâm hình chính (đọc lại: bóng trục / tên / dim đã theo tỷ lệ mới).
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

            string text = $"{hit.Title} → {normalized} {(landscape ? "ngang" : "dọc")} 1:{scale.ToString("0.##", CultureInfo.InvariantCulture)}";
            string tail = note.Length > 0 ? ", " + char.ToLower(note[0], CultureInfo.CurrentCulture) + note.Substring(1) : string.Empty;
            return new SheetContentResult { Message = text + tail, Warning = note.Length > 0 };
        }

        /// <summary>Khung + hình chính của khung (mặt bằng tầng hoặc kịch bản).</summary>
        private sealed class Hit
        {
            public Hit(ObjectId frameId, SheetFrame frame, SheetViewCandidate main, ObjectId viewObjectId, string title, double scale, double levelScale)
            {
                FrameId = frameId;
                Frame = frame;
                Main = main;
                ViewObjectId = viewObjectId;
                Title = title;
                Scale = scale;
                LevelScale = levelScale;
            }

            public ObjectId FrameId { get; }

            public SheetFrame Frame { get; }

            public SheetViewCandidate Main { get; }

            /// <summary>Tên mặt bằng tầng / bản chèn bản vẽ kịch bản.</summary>
            public ObjectId ViewObjectId { get; }

            public string Title { get; }

            /// <summary>Tỷ lệ thật của hình (mặt bằng: tầng → ghi riêng trên khung mặt bằng cũ → Cài đặt; kịch bản: riêng → tầng).</summary>
            public double Scale { get; }

            /// <summary>Tỷ lệ tầng của hình.</summary>
            public double LevelScale { get; }

            public PlanView? Plan { get; set; }

            public ScenarioView? Scenario { get; set; }

            public SectionView? Section { get; set; }

            public string LevelId => Plan?.LevelId ?? Scenario?.LevelId ?? string.Empty;

            public string ViewId => Main.Id;
        }

        /// <summary>
        /// Khung + hình chính của khung khi hình chính là mặt bằng tầng / kịch bản. <paramref name="viewId"/> ≠ null → chỉ nhận hình đó (đọc lại sau khi vẽ lại — khung bao
        /// hình đã lớn / nhỏ theo tỷ lệ mới nên không tra lại theo tâm).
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
            List<SheetViewCandidate> candidates = Candidates(tr, db, set, settings);
            SheetViewCandidate? main;
            if (viewId != null)
            {
                main = candidates.FirstOrDefault(p => p.Id == viewId);
            }
            else
            {
                (double w, double h) = SheetRules.Size(frame);
                var min = new Vector2(reference.Position.X, reference.Position.Y);
                main = SheetViews.Main(min, min + new Vector2(w, h), candidates);
            }

            if (main is null)
            {
                return null;
            }

            if (main.Kind == SheetViewKinds.Plan && set.Plans.FirstOrDefault(p => p.View.Id == main.Id) is (ObjectId planId, PlanView plan) && plan != null)
            {
                double planScale = LevelScales.Plan(project, settings, plan.LevelId, plan.Scale);
                return new Hit(id, frame, main, planId, PlanTitle(project, plan.LevelId), planScale, planScale) { Plan = plan };
            }

            if (main.Kind == SheetViewKinds.Scenario && set.Scenarios.FirstOrDefault(s => s.View.Id == main.Id) is (ObjectId scenarioId, ScenarioView scenario) && scenario != null)
            {
                PlanView? source = set.Plans.FirstOrDefault(p => p.Id.Handle.Value == scenario.PlanHandle && p.View.LevelId == scenario.LevelId).View
                    ?? set.Plans.Select(p => p.View).FirstOrDefault(p => p.LevelId == scenario.LevelId); // như bộ vẽ: mặt bằng nguồn theo handle, mất → cùng tầng
                double levelScale = LevelScales.Plan(project, settings, scenario.LevelId, source?.Scale ?? 0);
                string levelName = project.Levels.FirstOrDefault(l => l.Id == scenario.LevelId)?.Name ?? string.Empty;
                string title = ScenarioRules.Title(scenario, ScenarioRules.Find(ViewTemplateStore.Read(tr, db, out _), scenario.TemplateId), levelName);
                return new Hit(id, frame, main, scenarioId, Sentence(title), ScenarioRules.ScaleOf(scenario, levelScale), levelScale) { Scenario = scenario };
            }

            if (main.Kind == SheetViewKinds.Section && set.Sections.FirstOrDefault(s => s.View.Id == main.Id) is (ObjectId sectionId, SectionView section) && section != null)
            {
                double fallback = LevelScales.Default(settings);
                string drawn = !string.IsNullOrWhiteSpace(section.Title) ? section.Title : new ViewRenderer(tr, db, settings, project).SectionAutoTitle(section);
                return new Hit(id, frame, main, sectionId, Sentence(drawn), SectionRules.ScaleOf(section, fallback), fallback) { Section = section };
            }

            return null;
        }

        /// <summary>
        /// Hình trên Model có thể là hình chính của khung: mặt bằng tầng (Id = mã khung mặt bằng; khung bao lưới — cả bóng trục theo tỷ lệ của lưới — + tên bản vẽ + bộ
        /// dim / tag bám lưới) và bản vẽ kịch bản (Id = mã kịch bản; khung bao bản chèn).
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

            foreach ((ObjectId scenarioId, ScenarioView view) in set.Scenarios)
            {
                if (!string.IsNullOrEmpty(view.Id) && Extents(tr, scenarioId) is (Vector2 a, Vector2 b))
                {
                    result.Add(new SheetViewCandidate(SheetViewKinds.Scenario, view.Id, a, b));
                }
            }

            foreach ((ObjectId sectionId, SectionView view) in set.Sections)
            {
                if (!string.IsNullOrEmpty(view.Id) && Extents(tr, sectionId) is (Vector2 a, Vector2 b))
                {
                    result.Add(new SheetViewCandidate(SheetViewKinds.Section, view.Id, a, b)); // khung mặt cắt / mặt đứng công trình (B6c3b)
                }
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

        private static string PlanTitle(ProjectModel project, string levelId)
        {
            string name = project.Levels.FirstOrDefault(l => l.Id == levelId)?.Name ?? string.Empty;
            return name.Length > 0 ? "Mặt bằng " + name : "Mặt bằng tầng";
        }

        /// <summary>Tên bản vẽ (chữ HOA trên bản vẽ) → viết như câu cho bảng nhỏ.</summary>
        private static string Sentence(string title)
        {
            string lower = (title ?? string.Empty).Trim().ToLower(CultureInfo.CurrentCulture);
            return lower.Length == 0 ? "Bản vẽ kịch bản" : char.ToUpper(lower[0], CultureInfo.CurrentCulture) + lower.Substring(1);
        }
    }
}
