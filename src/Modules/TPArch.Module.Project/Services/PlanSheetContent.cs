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
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Matrix3d = Autodesk.AutoCAD.Geometry.Matrix3d;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel khung tên cho các khung của module Công trình (B6b + B6c): khung của bộ triển khai → <see cref="DeploySheetContent"/>; khung có hình chính là mặt bằng
    /// tầng / bản vẽ kịch bản / mặt cắt công trình / trích đoạn → <see cref="PlanSheetContent"/>. Khác → null (module Bộ bản vẽ tự đổi khung).
    /// </summary>
    internal sealed class ProjectSheetContent : ISheetContent
    {
        private readonly DeploySheetContent _deploy = new DeploySheetContent();
        private readonly PlanSheetContent _plan = new PlanSheetContent();

        public SheetContentInfo? Describe(long sheetHandle) => _deploy.Describe(sheetHandle) ?? _plan.Describe(sheetHandle);

        public SheetContentResult? Apply(long sheetHandle, string paper, bool landscape, double scale, bool auto) =>
            _deploy.Apply(sheetHandle, paper, landscape, scale, auto) ?? _plan.Apply(sheetHandle, paper, landscape, scale);

        public bool IsViewBorder(long entityHandle) => _deploy.IsViewBorder(entityHandle);

        public string BorderView(long entityHandle) => _deploy.BorderView(entityHandle);

        public SheetContentInfo? DescribeView(long sheetHandle, string view) => _deploy.DescribeView(sheetHandle, view);

        public SheetContentResult? Toggle(long sheetHandle, string view, string id, bool on) => _deploy.Toggle(sheetHandle, view, id, on);

        public SheetContentResult? SetViewScale(long sheetHandle, string view, double scale) => _deploy.SetViewScale(sheetHandle, view, scale);

        public IReadOnlyList<long> Row(long sheetHandle) => _deploy.Row(sheetHandle); // mặt bằng tầng / kịch bản: khung đứng riêng, không có hàng

        /// <summary>Chỉ hình bộ triển khai dời được theo khung — mặt bằng tầng / mặt cắt / trích đoạn / kịch bản là mô hình hoặc khung nhìn có toạ độ trong dữ liệu: không dời.</summary>
        public bool CanMoveContent(long sheetHandle) => _deploy.CanMoveContent(sheetHandle);

        public IReadOnlyCollection<long> MoveContent(IReadOnlyList<(long Sheet, double Dx, double Dy)> moves) => _deploy.MoveContent(moves);
    }


    /// <summary>
    /// Khung có hình chính là MẶT BẰNG TẦNG (B6c1) hoặc BẢN VẼ KỊCH BẢN (B6c3) — người dùng chốt 17/11 câu 1, 2, 4, 5:
    /// <list type="bullet">
    /// <item>mặt bằng tầng: tỷ lệ khung = tỷ lệ của tầng — đổi → tầng mang tỷ lệ mới, chú thích của tầng vẽ lại;</item>
    /// <item>kịch bản: tỷ lệ khung = tỷ lệ riêng của kịch bản (chưa đặt = tỷ lệ tầng) — đổi → chú thích trong bản chép phóng / thu, tầng gốc không đổi;</item>
    /// <item>mặt cắt / mặt đứng công trình (B6c3b): tỷ lệ riêng của mặt cắt (chưa đặt = Cài đặt) — đổi → chữ / dim / bóng trục / cos vẽ lại, cấu kiện giữ cỡ thật;</item>
    /// <item>trích đoạn (B6c3c): tỷ lệ khung = tỷ lệ khung ghi trên trích đoạn (lúc tạo = tỷ lệ mặt bằng) — đổi → độ phóng = tỷ lệ khung ÷ tỷ lệ trích đoạn. Trích đoạn nằm cạnh
    /// hình chính khác trong cùng khung cũng tính lại độ phóng theo tỷ lệ khung mới.</item>
    /// </list>
    /// Khung đổi cỡ quanh tâm hình chính. Không có ô "Tự"; hình không vừa khổ → dòng nhắc vàng, không tự đổi.
    /// </summary>
    internal sealed class PlanSheetContent
    {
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
            (Hit? hit, bool sectionPending) = doc.ReadOnly(tr =>
            {
                Hit? found = Find(tr, db, project, settings, sheetHandle, null);
                bool section = (found?.Section != null || found?.Detail != null) && tr.GetObject(found.ViewObjectId, OpenMode.ForRead) is BlockReference sectionRef
                    && IsPending(tr, sectionRef);
                return (found, section);
            });
            BuildingLevel? level = hit is null ? null : project.Levels.FirstOrDefault(l => l.Id == hit.LevelId);
            if (hit is null || (hit.Plan != null && level is null))
            {
                return null; // không phải khung mặt bằng tầng / kịch bản / mặt cắt / trích đoạn → module Bộ bản vẽ tự đổi khung
            }

            var warnings = new List<string>();
            if (sectionPending)
            {
                // Người dùng chốt 23/11: không chặn đổi khổ / tỷ lệ — chữ / xoay sửa tay chưa đồng bộ của mặt cắt / trích đoạn được NHẬN trước (như TPA_SYMBOL_SYNC
                // cho riêng nó — không ghi đè im lặng, ADR-0011), rồi đổi như thường. Khung tên sửa tay: module Bộ bản vẽ nhận lúc dời khung (UpdateSheet).
                long viewHandle = hit.ViewObjectId.Handle.Value;
                db.Run(tr => warnings.AddRange(SymbolEditSync.Sync(tr, db, settings, project, new[] { viewHandle }, out _, out _)));
                warnings.Insert(0, "đã nhận sửa tay trên " + (hit.Detail != null ? "trích đoạn" : "mặt cắt") + " trước khi đổi");
                hit = doc.ReadOnly(tr => Find(tr, db, project, settings, sheetHandle, null));
                if (hit is null)
                {
                    return new SheetContentResult { Message = warnings[0], Warning = true };
                }
            }

            string normalized = SheetPapers.Normalize(paper);
            if (normalized.Length == 0)
            {
                normalized = RoomDeploy.DefaultPaper;
            }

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
                else if (hit.Detail != null)
                {
                    // Khung chỉ có trích đoạn: tỷ lệ khung đổi → độ phóng tính lại (trích đoạn giữ tỷ lệ riêng) — làm ở RescaleDetails ngay dưới.
                }
                else if (hit.Section != null)
                {
                    // Mặt cắt / mặt đứng đổi tỷ lệ riêng (B6c3b): chữ / dim / bóng trục / cos của khung vẽ lại; bằng Cài đặt → bỏ giá trị riêng (theo Cài đặt về sau).
                    SectionView view = hit.Section;
                    view.Scale = SectionRules.OwnScale(scale, LevelScales.Default(settings));
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        renderer.UpdateSection((BlockReference)tr.GetObject(hit.ViewObjectId, OpenMode.ForWrite, false, true), view); // layer khóa vẫn vẽ lại (như ⟳)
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
                        renderer.UpdateScenario((BlockReference)tr.GetObject(hit.ViewObjectId, OpenMode.ForWrite, false, true), view,
                            ScenarioRules.Find(ViewTemplateStore.Read(tr, db, out _), view.TemplateId));
                        warnings.AddRange(renderer.Warnings);
                    });
                }

                RescaleDetails(db, project, settings, hit, scale, warnings);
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
                note = "khung chưa đổi (không còn khung này / khung bị khóa)";
            }

            if (note.Length == 0)
            {
                note = warnings.Distinct().FirstOrDefault() ?? string.Empty;
            }

            string? adoptedNote = sectionPending ? warnings.FirstOrDefault(w => w.StartsWith("đã nhận", StringComparison.Ordinal)) : null;
            if (adoptedNote != null && note != adoptedNote)
            {
                note = adoptedNote + (note.Length > 0 ? "; " + note : string.Empty); // câu nhận sửa tay luôn tới người dùng (23/11)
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

            /// <summary>Hình chính là trích đoạn (khung chỉ có trích đoạn — B6c3c).</summary>
            public DetailView? Detail { get; set; }

            /// <summary>Trích đoạn KHÁC hình chính có tâm trong khung: đổi tỷ lệ khung → độ phóng tính lại (giữ tỷ lệ trích đoạn — B6c câu 4).</summary>
            public List<(ObjectId Id, DetailView View)> Details { get; } = new List<(ObjectId Id, DetailView View)>();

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
            (double w, double h) = SheetRules.Size(frame);
            var min = new Vector2(reference.Position.X, reference.Position.Y);
            List<SheetViewCandidate> inside = SheetViews.Inside(min, min + new Vector2(w, h), candidates);
            SheetViewCandidate? main = viewId != null ? candidates.FirstOrDefault(p => p.Id == viewId) : inside.FirstOrDefault();
            if (main is null)
            {
                return null;
            }

            Hit? hit = MainHit(tr, db, project, settings, id, frame, main, set);
            if (hit != null)
            {
                foreach (SheetViewCandidate other in inside.Where(c => c.Kind == SheetViewKinds.Detail && c.Id != main.Id))
                {
                    if (set.Details.FirstOrDefault(d => d.View.Id == other.Id) is (ObjectId detailId, DetailView detail) && detail != null)
                    {
                        hit.Details.Add((detailId, detail));
                    }
                }
            }

            return hit;
        }

        private static Hit? MainHit(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, ObjectId id, SheetFrame frame, SheetViewCandidate main, ViewSet set)
        {

            if (main.Kind == SheetViewKinds.Plan && set.Plans.FirstOrDefault(p => p.View.Id == main.Id) is (ObjectId planId, PlanView plan) && plan != null)
            {
                double planScale = LevelScales.Plan(project, settings, plan.LevelId, plan.Scale);
                return new Hit(id, frame, main, planId, PlanTitle(project, plan.LevelId), planScale, planScale) { Plan = plan };
            }

            if (main.Kind == SheetViewKinds.Scenario && set.Scenarios.FirstOrDefault(s => s.View.Id == main.Id) is (ObjectId scenarioId, ScenarioView scenario) && scenario != null)
            {
                PlanView? source = set.Plans.FirstOrDefault(p => p.Id.Handle.Value == scenario.PlanHandle && p.View.LevelId == scenario.LevelId).View
                    ?? set.Plans.Select(p => p.View).FirstOrDefault(p => p.LevelId == scenario.LevelId); // như bộ vẽ: mặt bằng nguồn theo handle, mất → cùng tầng
                double levelScale = string.IsNullOrEmpty(scenario.PlanScanId)
                    ? LevelScales.Plan(project, settings, scenario.LevelId, source?.Scale ?? 0)
                    : LevelScales.Of(project, settings, scenario.LevelId); // V6: như ScenarioRenderer.FillScenarioFromScan
                string levelName = project.Levels.FirstOrDefault(l => l.Id == scenario.LevelId)?.Name ?? string.Empty;
                if (!string.IsNullOrEmpty(scenario.PlanScanId) && PlanScanStore.Find(tr, db, project, settings, new[] { scenario.PlanScanId }).FirstOrDefault() is PlanScan scan)
                {
                    levelName = PlanScans.NameOf(scan, project.Levels); // V6: mặt bằng đã quét (cos tự do → "Cos +3.300")
                }

                string title = ScenarioRules.Title(scenario, ScenarioRules.Find(ViewTemplateStore.Read(tr, db, out _), scenario.TemplateId), levelName);
                return new Hit(id, frame, main, scenarioId, Sentence(title), ScenarioRules.ScaleOf(scenario, levelScale), levelScale) { Scenario = scenario };
            }

            if (main.Kind == SheetViewKinds.Section && set.Sections.FirstOrDefault(s => s.View.Id == main.Id) is (ObjectId sectionId, SectionView section) && section != null)
            {
                double fallback = LevelScales.Default(settings);
                string drawn = !string.IsNullOrWhiteSpace(section.Title) ? section.Title : new ViewRenderer(tr, db, settings, project).SectionAutoTitle(section);
                return new Hit(id, frame, main, sectionId, Sentence(drawn), SectionRules.ScaleOf(section, fallback), fallback) { Section = section };
            }

            if (main.Kind == SheetViewKinds.Detail && set.Details.FirstOrDefault(d => d.View.Id == main.Id) is (ObjectId detailId, DetailView detail) && detail != null)
            {
                double fallback = LevelScales.Default(settings);
                return new Hit(id, frame, main, detailId, Sentence(DetailRules.Title(detail)), DetailRules.FrameScale(detail, fallback), fallback) { Detail = detail };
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
                if (!string.IsNullOrEmpty(view.Id) && !IsCopy(tr, db, sectionId, BimKinds.Section) && Extents(tr, sectionId) is (Vector2 a, Vector2 b))
                {
                    result.Add(new SheetViewCandidate(SheetViewKinds.Section, view.Id, a, b)); // khung mặt cắt / mặt đứng công trình (B6c3b)
                }
            }

            foreach ((ObjectId detailId, DetailView view) in set.Details)
            {
                if (!string.IsNullOrEmpty(view.Id) && !IsCopy(tr, db, detailId, BimKinds.Detail) && DetailExtents(tr, detailId) is (Vector2 a, Vector2 b))
                {
                    result.Add(new SheetViewCandidate(SheetViewKinds.Detail, view.Id, a, b)); // khung trích đoạn (B6c3c) — luôn xếp sau hình chính khác
                }
            }

            return result;
        }

        /// <summary>
        /// Tỷ lệ khung đổi → mọi trích đoạn trong khung (hình chính là trích đoạn + trích đoạn cạnh hình chính) ghi tỷ lệ khung mới, độ phóng tính lại, vẽ lại (cùng lệnh → một
        /// bước UNDO). Trích đoạn có sửa chưa quét → giữ + báo.
        /// </summary>
        private static void RescaleDetails(Database db, ProjectModel project, ProjectSettings settings, Hit hit, double scale, List<string> warnings)
        {
            var details = new List<(ObjectId Id, DetailView View)>(hit.Details);
            if (hit.Detail != null)
            {
                details.Insert(0, (hit.ViewObjectId, hit.Detail));
            }

            if (details.Count == 0)
            {
                return;
            }

            db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach ((ObjectId detailId, DetailView view) in details)
                {
                    if (detailId.IsErased)
                    {
                        continue;
                    }

                    if (IsCopy(tr, db, detailId, BimKinds.Detail))
                    {
                        warnings.Add($"Trích đoạn {view.Name}: bản chép chưa đồng bộ — giữ độ phóng cũ"); // trùng mã với bản gốc ở khung khác
                        continue;
                    }

                    DetailView current = view;
                    if (IsPending(tr, (BlockReference)tr.GetObject(detailId, OpenMode.ForRead)))
                    {
                        // Chữ / xoay sửa tay chưa đồng bộ → nhận trước rồi đổi (23/11 — không chặn); đọc lại dữ liệu (TY_LE sửa tay đổi tỷ lệ trích đoạn).
                        warnings.AddRange(SymbolEditSync.Sync(tr, db, settings, project, new[] { detailId.Handle.Value }, out _, out _));
                        warnings.Add($"Trích đoạn {view.Name}: đã nhận sửa tay trước khi đổi");
                        if (detailId.IsErased || !(EnvelopeStore.Read(tr, (BlockReference)tr.GetObject(detailId, OpenMode.ForRead)) is DataEnvelope data)
                            || !DetailStorage.IsDetail(data))
                        {
                            continue;
                        }

                        current = DetailStorage.Details.Unwrap(data);
                    }

                    if (!(ViewUpdater.WritableFrame(tr, db, detailId, BimKinds.Detail) is BlockReference reference))
                    {
                        warnings.Add($"Trích đoạn {current.Name}: chưa vẽ lại được — giữ độ phóng cũ");
                        continue;
                    }

                    current.PlanScale = scale;
                    renderer.UpdateDetail(reference, current);
                }

                warnings.AddRange(renderer.Warnings);
            });
        }

        private static bool IsPending(Transaction tr, BlockReference reference) =>
            ViewUpdater.HasPendingText(tr, reference) || ViewUpdater.HasPendingTilt(tr, reference);

        /// <summary>Bản COPY chưa đồng bộ (trùng mã với bản gốc) — không làm hình chính / không đổi theo khung (bản gốc ở khung khác).</summary>
        private static bool IsCopy(Transaction tr, Database db, ObjectId id, string kind) =>
            !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
            && ToolBlocks.IsCopy(tr, db, reference, o => ViewFrameSync.KindOf(tr, o) == kind);

        /// <summary>
        /// Khung bao trích đoạn KHÔNG tính bản chép lồng (block ẩn danh đã XCLIP — khung bao của nó là cả phần bị cắt): viền + trục + bóng + dim + tên (thuộc tính).
        /// </summary>
        private static (Vector2, Vector2)? DetailExtents(Transaction tr, ObjectId id)
        {
            if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference))
            {
                return null;
            }

            var points = new List<Vector2>();
            void Take(Entity entity, Matrix3d transform)
            {
                try
                {
                    Extents3d box = entity.GeometricExtents;
                    box.TransformBy(transform);
                    points.Add(new Vector2(box.MinPoint.X, box.MinPoint.Y));
                    points.Add(new Vector2(box.MaxPoint.X, box.MaxPoint.Y));
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // không có khung bao
                }
            }

            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId child in block)
            {
                if (child.IsErased || !(tr.GetObject(child, OpenMode.ForRead) is Entity entity) || entity is AttributeDefinition)
                {
                    continue; // vẽ lại trong cùng lệnh: nét cũ đã xóa vẫn nằm trong định nghĩa (eWasErased — ảnh thử B6c3c)
                }

                if (entity is BlockReference nested
                    && (nested.BlockTableRecord.IsErased || ((BlockTableRecord)tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead)).IsAnonymous))
                {
                    continue; // bản chép từ mặt bằng (đã cắt theo viền — viền đã tính)
                }

                Take(entity, reference.BlockTransform);
            }

            foreach (ObjectId attributeId in reference.AttributeCollection)
            {
                if (!attributeId.IsErased && tr.GetObject(attributeId, OpenMode.ForRead) is AttributeReference attribute && !attribute.Invisible)
                {
                    Take(attribute, Matrix3d.Identity);
                }
            }

            return points.Count == 0 ? (Extents(tr, id))
                : (new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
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
