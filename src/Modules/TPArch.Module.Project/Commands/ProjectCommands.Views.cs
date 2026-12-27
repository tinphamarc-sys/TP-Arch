using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Khung nhìn P2c-3 (spec docs/specs/project/README.md "Khung mặt bằng"): mặt bằng tầng (lưới chung + tên bản vẽ + cos sàn),
    /// ghi cos gắn tầng, cập nhật, tạo ký hiệu cos tự vẽ vào thư viện cá nhân.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>
        /// Mặt bằng tầng: chọn điểm gốc (giao trục đầu) → block lưới chung + tên "MẶT BẰNG TẦNG n" + tỷ lệ dưới lưới + ký hiệu cos sàn
        /// ở ô lưới đầu. [Tang] chọn tầng khác; [Moi] đặt mặt bằng MỌI tầng cạnh nhau. Tầng vừa tạo thành tầng đang vẽ.
        /// </summary>
        [CommandMethod(ProjectCommandNames.PlanView)]
        public void PlanViewCommand()
        {
            Run("tạo mặt bằng tầng", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                if (project.Levels.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có tầng — bấm \"Thiết lập tầng & cao độ\" ở tab Công trình trước.");
                    return;
                }

                BuildingLevel level = project.CurrentLevel ?? ProjectRules.Sorted(project.Levels)[0];
                bool all = false;
                Point3d? picked = null;
                while (picked is null)
                {
                    var options = new PromptPointOptions(
                        all
                            ? "\nĐiểm gốc mặt bằng tầng thấp nhất (các tầng khác xếp sang phải)"
                            : $"\nĐiểm gốc mặt bằng \"{level.Name}\" (giao trục đầu)")
                    {
                        AllowNone = false,
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.AddKey("Level", "T", "Chọn tầng");
                    options.Keywords.AddKey("All", "M", "Mọi tầng");
                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        if (result.StringResult == "All")
                        {
                            all = true;
                        }
                        else if (ChooseLevel(ed, project, "\nTầng cần vẽ mặt bằng") is BuildingLevel chosen)
                        {
                            level = chosen;
                            all = false;
                        }

                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked = result.Value;
                }

                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                Point3d o = picked.Value.TransformBy(ucs);
                Vector3d x = Vector3d.XAxis.TransformBy(ucs);
                double angle = Math.Atan2(x.Y, x.X);
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                double step = ViewRules.PlanStep(project.Grid, GridBubble.Reach(project.Levels.Select(l => LevelScales.Of(project, settings, l.Id)).DefaultIfEmpty(LevelScales.Default(settings)).Max())); // tầng tỷ lệ lớn không chồng tầng bên cạnh (B6c)
                List<BuildingLevel> levels = all ? ProjectRules.Sorted(project.Levels) : new List<BuildingLevel> { level };

                var warnings = new List<string>();
                ViewUpdater.Prepare(doc.Database, project, warnings);
                Database db = doc.Database;
                db.Run(tr =>
                {
                    var grids = new GridRenderer(tr, db, settings);
                    var views = new ViewRenderer(tr, db, settings, project);
                    for (int i = 0; i < levels.Count; i++)
                    {
                        var origin = new Vector2(o.X + (Math.Cos(angle) * step * i), o.Y + (Math.Sin(angle) * step * i));
                        ObjectId gridId = grids.Create(new PlacedGrid(project.Grid.Clone(), origin.X, origin.Y, angle)
                        {
                            Scale = LevelScales.Own(project, levels[i].Id), // B6c: bóng trục theo tỷ lệ tầng
                        });

                        var view = new PlanView
                        {
                            LevelId = levels[i].Id,
                            OriginX = origin.X,
                            OriginY = origin.Y,
                            Angle = angle,
                            GridHandle = gridId.Handle.Value,
                        };
                        views.CreatePlanView(view);

                        Vector2 local = ViewRules.DefaultMarkPosition(project.Grid);
                        Vector2 at = origin + new Vector2(
                            (local.X * Math.Cos(angle)) - (local.Y * Math.Sin(angle)),
                            (local.X * Math.Sin(angle)) + (local.Y * Math.Cos(angle)));
                        views.CreateMark(new LevelMark { LevelId = levels[i].Id }, at.ToPoint3d(), 0);
                    }

                    warnings.AddRange(views.Warnings);
                });

                ed.WriteMessage(all
                    ? $"\nTP-Arch: đã vẽ {levels.Count} mặt bằng tầng (lưới + tên + cos sàn), xếp cách nhau {step:0}."
                    : $"\nTP-Arch: đã vẽ mặt bằng \"{level.Name}\" — tầng đang vẽ = {level.Name}.");
                ed.WriteMessage("\n  Bấm chọn khung tên mặt bằng → tầng đang vẽ đổi theo; ký hiệu cos dời / copy tùy ý.");
                PrintWarnings(ed, warnings);
                service.SetWorkingLevel(levels[0].Id);
            });
        }

        /// <summary>
        /// Ghi cos: bấm điểm → ký hiệu ▽ + cos của tầng chứa điểm (trong khung mặt bằng nào) hoặc tầng đang vẽ.
        /// [Lech] độ lệch so với cos tầng (vd. −50 sàn WC); [Tang] chọn tầng. Đổi cos tầng → Cập nhật là chữ đổi theo.
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelMark)]
        public void LevelMarkCommand()
        {
            Run("ghi cos", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                bool free = project.Levels.Count == 0; // chưa có tầng → cos tự do: gõ số (C), không bắt tạo tầng trước (ADR-0025)
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                ViewUpdater.Prepare(db, project, warnings);
                double offset = 0;
                BuildingLevel? fixedLevel = null;
                int placed = 0;
                while (true)
                {
                    string where = fixedLevel != null ? $"tầng \"{fixedLevel.Name}\"" : "tầng theo khung mặt bằng / tầng đang vẽ";
                    string lech = Math.Abs(offset) > 1e-9 ? $", lệch {offset.ToString("+0;-0", CultureInfo.InvariantCulture)}" : string.Empty;
                    var options = new PromptPointOptions(free ? $"\nĐiểm đặt cos {ProjectRules.FormatCos(offset)}" : $"\nĐiểm đặt cos ({where}{lech})")
                    {
                        AllowNone = true,
                        AppendKeywordsToMessage = true,
                    };
                    if (free)
                    {
                        options.Keywords.AddKey("Cos", "C", "Cos");
                    }
                    else
                    {
                        options.Keywords.AddKey("Offset", "L", "Lệch");
                        options.Keywords.AddKey("Level", "T", "Tầng");
                    }

                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        if (result.StringResult == "Cos")
                        {
                            PromptDoubleResult value = ed.GetDouble(new PromptDoubleOptions("\nCos (mm, vd. 3600 = +3.600, -50 = -0.050): ")
                            {
                                DefaultValue = offset,
                                UseDefaultValue = true,
                            });
                            if (value.Status == PromptStatus.OK)
                            {
                                offset = value.Value;
                            }
                        }
                        else if (result.StringResult == "Offset")
                        {
                            PromptDoubleResult value = ed.GetDouble(new PromptDoubleOptions("\nLệch so với cos tầng (mm, vd. -50 sàn WC; 0 = đúng cos tầng): ")
                            {
                                DefaultValue = offset,
                                UseDefaultValue = true,
                            });
                            if (value.Status == PromptStatus.OK)
                            {
                                offset = value.Value;
                            }
                        }
                        else
                        {
                            fixedLevel = ChooseLevel(ed, project, "\nTầng cho ký hiệu cos (0 = theo khung mặt bằng)", allowAuto: true);
                        }

                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    Point3d point = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    string levelId = free
                        ? string.Empty
                        : fixedLevel?.Id
                            ?? db.Run(tr => ViewReader.LevelAt(tr, db, project, settings, new Vector2(point.X, point.Y)))
                            ?? project.CurrentLevel?.Id
                            ?? project.Levels[0].Id;
                    var mark = new LevelMark { LevelId = levelId, Offset = offset };
                    db.Run(tr =>
                    {
                        var views = new ViewRenderer(tr, db, settings, project);
                        views.CreateMark(mark, point, 0);
                        warnings.AddRange(views.Warnings);
                    });
                    placed++;
                    ed.WriteMessage(free ? $"\n  {ViewRules.MarkText(project, mark)}" : $"\n  {ViewRules.MarkText(project, mark)} ({project.Levels.First(l => l.Id == levelId).Name})");
                }

                if (placed > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã ghi {placed} cos.");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Trích đoạn: kéo khung vùng trên mặt bằng (2 góc, theo UCS) → điểm đặt bản phóng to (V6: không hỏi tỷ lệ / ký hiệu — tỷ lệ = trích đoạn gần nhất trong bản vẽ, chưa có thì
        /// mặt bằng ÷ 4; ký hiệu tự đánh số; đổi ở mini panel khung tên).
        /// Vẽ khung vùng nét + bóng "TĐn" trên mặt bằng và khung trích đoạn: nét trong vùng phóng (planScale / n), cắt theo vùng,
        /// lưới cắt + dim trục số thật, tên "TRÍCH ĐOẠN TĐn" + "TL 1:n". Cập nhật = chép lại từ mặt bằng.
        /// </summary>
        [CommandMethod(ProjectCommandNames.Callout)]
        public void CalloutCommand()
        {
            Run("tạo trích đoạn", (doc, ed, service) =>
            {
                PromptPointResult first = ed.GetPoint("\nGóc thứ nhất vùng trích trên mặt bằng (vd. quanh phòng WC): ");
                if (first.Status != PromptStatus.OK)
                {
                    return;
                }

                PromptPointResult second = ed.GetCorner("\nGóc đối diện: ", first.Value);
                if (second.Status != PromptStatus.OK)
                {
                    return;
                }

                // Toạ độ UCS → vùng thẳng theo UCS (góc vùng = góc trục X của UCS).
                double width = Math.Abs(second.Value.X - first.Value.X);
                double height = Math.Abs(second.Value.Y - first.Value.Y);
                if (width < 1 || height < 1)
                {
                    ed.WriteMessage("\nTP-Arch: vùng trích quá nhỏ.");
                    return;
                }

                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                Point3d c = new Point3d((first.Value.X + second.Value.X) / 2, (first.Value.Y + second.Value.Y) / 2, 0).TransformBy(ucs);
                Vector3d xAxis = Vector3d.XAxis.TransformBy(ucs);
                double angle = Math.Atan2(xAxis.Y, xAxis.X);
                var center = new Vector2(c.X, c.Y);

                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                string? levelId = db.Run(tr => ViewReader.LevelAt(tr, db, project, settings, center)) ?? project.CurrentLevel?.Id;
                double planScale = db.Run(tr => new ViewRenderer(tr, db, settings, project).ScaleAtPoint(center)); // tỷ lệ khung lúc tạo = tỷ lệ mặt bằng chứa vùng (lưới — B6c)
                ViewSet existing = db.Run(tr => ViewReader.All(tr, db));
                double lastScale = existing.Details.Select(d => d.View.DetailScale).LastOrDefault(s => s > 0);
                int detailScale = (int)Math.Max(1, Math.Round(lastScale > 0 ? lastScale : planScale / 4)); // như lần trước (V6) — không hỏi
                string label = DetailRules.NextName(existing.Details.Select(d => d.View.Name).Concat(existing.Callouts.Select(x => x.Callout.Name)));
                PromptPointResult place = ed.GetPoint($"\nĐiểm đặt trích đoạn {label} 1:{detailScale} (tâm bản phóng to — chỗ trống ngoài mặt bằng): ");
                if (place.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d position = place.Value.TransformBy(ucs);
                var view = new DetailView
                {
                    Name = label,
                    LevelId = levelId ?? string.Empty,
                    CenterX = center.X,
                    CenterY = center.Y,
                    Width = width,
                    Height = height,
                    Angle = angle,
                    DetailScale = detailScale,
                    PlanScale = planScale,
                };

                var warnings = new List<string>();
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    ObjectId boundary = renderer.CreateCallout(new CalloutBoundary { DetailId = view.Id, Name = label, Width = width, Height = height }, center, angle);
                    view.BoundaryHandle = boundary.Handle.Value;
                    renderer.CreateDetail(view, position);
                    warnings.AddRange(renderer.Warnings);
                });

                ed.WriteMessage(
                    $"\nTP-Arch: đã tạo trích đoạn {label} tỷ lệ 1:{detailScale} (phóng {view.Magnification:0.##} lần; đổi tỷ lệ / ký hiệu: bấm khung tên của trích đoạn)."
                    + " Dời, kéo khung vùng trích thì trích đoạn vẽ lại theo ngay; sửa mặt bằng thì bấm ⟳.");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Mặt cắt: điểm đầu / cuối đường cắt trên mặt bằng → bấm phía nhìn → ký hiệu (A, B…) → điểm đặt khung (điểm cos ±0.000 ở
        /// đầu trái). Vẽ đường cắt (nét đậm hai đầu + mũi tên phía nhìn + ký hiệu) và khung mặt cắt: vạch cos mọi tầng + ký hiệu cos +
        /// tên tầng, trục bị cắt + bóng tên + dim số thật, dim cao tầng, "MẶT CẮT A-A" + tỷ lệ. Tường / sàn bị cắt: P5.
        /// </summary>
        [CommandMethod(ProjectCommandNames.SectionView)]
        public void SectionViewCommand() => CreateVerticalView(elevation: false);

        /// <summary>
        /// Mặt đứng (R5b): như mặt cắt nhưng đường nhìn đặt NGOÀI công trình, không cắt gì — mọi tường / cột / dầm / sàn phía nhìn là
        /// hình chiếu đã che khuất, có đường mặt đất đậm; tên "MẶT ĐỨNG TRỤC 1-5" theo trục đầu → cuối (trục kéo dài vô hạn).
        /// </summary>
        [CommandMethod(ProjectCommandNames.ElevationView)]
        public void ElevationViewCommand() => CreateVerticalView(elevation: true);

        private static void CreateVerticalView(bool elevation)
        {
            string what = elevation ? "mặt đứng" : "mặt cắt";
            Run("tạo " + what, (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent(); // chưa có tầng vẫn vẽ: vạch cos theo ⚙ (ProjectRules.EffectiveLevels — ADR-0025)
                var firstOptions = new PromptPointOptions(elevation
                    ? "\nĐiểm đầu đường nhìn mặt đứng (đặt NGOÀI công trình, song song mặt nhà, trên mặt bằng tầng bất kỳ)"
                    : "\nĐiểm đầu đường cắt trên mặt bằng")
                {
                    AppendKeywordsToMessage = true,
                };
                if (!elevation)
                {
                    firstOptions.Keywords.AddKey("Axis", "T", "Trục (cắt dọc một trục)"); // G7: mặt cắt "dọc trục B"
                }

                PromptPointResult first = ed.GetPoint(firstOptions);
                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                Vector2 start, end;
                List<Vector2> path;
                Point3d sideBase;
                TransientPreview? drawn = null; // đường cắt đã bấm — giữ tới khi bấm phía nhìn
                string? axisTitle = null, axisName = null;
                if (first.Status == PromptStatus.Keyword)
                {
                    PromptPointResult pick = ed.GetPoint("\nBấm sát trục cần cắt dọc: ");
                    if (pick.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    Database gridDb = doc.Database;
                    List<PlacedGrid> grids = gridDb.Run(tr => GridReader.All(tr, gridDb)).Select(g => g.Grid).ToList();
                    Point3d at = pick.Value.TransformBy(ucs);
                    if (!SectionRules.AlongAxis(grids, new Vector2(at.X, at.Y), 2000, out start, out end, out string picked, out string reason))
                    {
                        ed.WriteMessage("\nTP-Arch: " + reason);
                        return;
                    }

                    axisName = picked;
                    axisTitle = SectionRules.AxisTitle(picked);
                    sideBase = pick.Value;
                    path = new List<Vector2> { start, end };
                }
                else
                {
                    if (first.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    // V6-2: mặt cắt bấm nhiều điểm (đường cắt gãy, đoạn sau tự vuông góc / song song đoạn đầu), Space / Enter = xong; mặt đứng 2 điểm.
                    var picked = new List<Point3d> { first.Value };
                    drawn = new TransientPreview();
                    {
                        while (true)
                        {
                            bool needMore = picked.Count < 2;
                            string message = elevation ? "\nĐiểm cuối đường nhìn: "
                                : needMore ? "\nĐiểm kế của đường cắt: "
                                : "\nĐiểm kế (đường cắt gãy) <Space = xong>: ";
                            PromptPointResult next = ed.GetPoint(new PromptPointOptions(message)
                            {
                                BasePoint = picked[picked.Count - 1],
                                UseBasePoint = true,
                                AllowNone = !needMore,
                            });
                            if (next.Status == PromptStatus.None)
                            {
                                break;
                            }

                            if (next.Status != PromptStatus.OK)
                            {
                                drawn.Dispose();
                                return;
                            }

                            drawn.Add(new Line(picked[picked.Count - 1].TransformBy(ucs), next.Value.TransformBy(ucs)), TransientPreview.TentativeColor);
                            picked.Add(next.Value);
                            if (elevation)
                            {
                                break;
                            }
                        }
                    }

                    path = SectionPaths.Orthogonalize(picked.Select(p =>
                    {
                        Point3d w = p.TransformBy(ucs);
                        return new Vector2(w.X, w.Y);
                    }).ToList());
                    if (path.Count < 2)
                    {
                        drawn.Dispose();
                        ed.WriteMessage("\nTP-Arch: đường cắt quá ngắn.");
                        return;
                    }

                    start = path[0];
                    end = path[path.Count - 1];
                    sideBase = picked[picked.Count - 1];
                }

                PromptPointResult side;
                try
                {
                    side = ed.GetPoint(new PromptPointOptions(elevation ? "\nBấm về phía CÔNG TRÌNH (phía nhìn): " : "\nBấm về PHÍA NHÌN (phía mũi tên): ") { BasePoint = sideBase, UseBasePoint = true });
                }
                finally
                {
                    drawn?.Dispose();
                }

                if (side.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d ps = side.Value.TransformBy(ucs);
                if (start.DistanceTo(end) < 1)
                {
                    ed.WriteMessage("\nTP-Arch: đường cắt quá ngắn.");
                    return;
                }

                Vector2 last = path[path.Count - 2];
                bool lookLeft = SectionPaths.Direction(path).Cross(new Vector2(ps.X, ps.Y) - last) >= 0; // gãy: phía nhìn theo đoạn cuối (cùng phương đoạn đầu)
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                PlanChoice plans = AskPlans(ed, db, project, settings, what); // V6-3: mặt bằng đã quét (Enter khi chưa có = mọi tầng theo lưới như cũ)
                if (plans.Cancelled)
                {
                    return;
                }

                ViewSet existing = db.Run(tr => ViewReader.All(tr, db));
                IEnumerable<string> usedNames = existing.Sections.Where(v => v.View.IsElevation == elevation).Select(v => v.View.Name)
                    .Concat(existing.Cuts.Where(c => SectionKinds.IsElevation(c.Cut.Kind) == elevation).Select(c => c.Cut.Name));
                List<string> used = usedNames.ToList();
                string suggested = elevation ? SectionRules.NextElevationName(used)
                    : axisName != null && axisName.Length > 0 && !used.Contains(axisName, StringComparer.OrdinalIgnoreCase) ? axisName // cắt dọc trục B → ký hiệu B
                    : SectionRules.NextName(used);
                PromptResult name = ed.GetString(new PromptStringOptions($"\nKý hiệu {what} <{suggested}>: ") { AllowSpaces = false });
                if (name.Status != PromptStatus.OK)
                {
                    return;
                }

                string label = string.IsNullOrWhiteSpace(name.StringResult) ? suggested : name.StringResult.Trim().ToUpperInvariant();
                PromptPointResult place = ed.GetPoint($"\nĐiểm đặt {what} (điểm cos ±0.000 ở đầu trái, chỗ trống ngoài mặt bằng): ");
                if (place.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d position = place.Value.TransformBy(ucs);
                var view = new SectionView
                {
                    Name = label,
                    StartX = start.X,
                    StartY = start.Y,
                    EndX = end.X,
                    EndY = end.Y,
                    LookLeft = lookLeft,
                    Kind = elevation ? SectionKinds.Elevation : SectionKinds.Section,
                    Title = axisTitle ?? string.Empty,
                };
                view.SetPath(path);
                view.PlanIds = plans.Plans.Select(p => p.Id).ToList();

                var warnings = new List<string>();
                ViewUpdater.Prepare(db, project, warnings);
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    var cut = new SectionCut { SectionId = view.Id, Name = label, Length = view.Length, LookLeft = lookLeft, Kind = view.Kind };
                    if (SectionPaths.IsStepped(path))
                    {
                        cut.Path = SectionPaths.ToLocal(path).SelectMany(p => new[] { p.X, p.Y }).ToList();
                    }

                    ObjectId cutId = renderer.CreateCut(cut, start, SectionPaths.Direction(path).Angle);
                    view.CutHandle = cutId.Handle.Value;
                    renderer.CreateSection(view, position);
                    warnings.AddRange(renderer.Warnings);
                });

                string source = plans.Plans.Count > 0
                    ? $"cấu kiện của {plans.Plans.Count} mặt bằng đã quét"
                    : $"{ProjectRules.EffectiveLevels(project.Levels, settings.Levels).Count} vạch cos tầng, tường / cột / dầm / sàn của mọi tầng";
                ed.WriteMessage(
                    $"\nTP-Arch: đã tạo {what} {label} — {source}"
                    + (elevation ? " (hình chiếu, đã che khuất)." : " (phần bị cắt tô đặc, phía sau nét mảnh).")
                    + $" Dời, kéo, lật đường cắt thì {what} vẽ lại theo ngay; sửa tường, cửa, cos tầng thì bấm ⟳.");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Cập nhật mọi khung mặt bằng (bám lưới, tên theo tầng) + ký hiệu cos (chữ theo cos tầng, kiểu ký hiệu).</summary>
        [CommandMethod(ProjectCommandNames.ViewUpdate, CommandFlags.UsePickSet | CommandFlags.Redraw)] // tự chạy sau đổi thiết lập: giữ lựa chọn
        public void ViewUpdateCommand()
        {
            Run("cập nhật khung nhìn", (doc, ed, service) =>
            {
                if (TPArch.Cad.AutoCAD.BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + TPArch.Cad.AutoCAD.BlockEditState.Message + ".");
                    return; // nét tool vẽ lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa (16/11)
                }

                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                ViewUpdater.Prepare(db, project, warnings);
                DeployBeams.EnsureAll(db, project, warnings); // 24/11: tầng của bộ triển khai chưa có dầm → dầm theo trục lưới (mỗi bộ một lần)
                (int plans, int marks) = db.Run(tr => ViewUpdater.UpdateAll(tr, db, project, settings, warnings));
                DeploySheetSync.Sync(db); // khung tên của bộ triển khai đi theo khổ / tỷ lệ mới (B6)
                int clips = db.Run(tr => ClipFilters.Harden(tr, db)); // khung cắt bản vẽ cũ → liên kết chặt: chép sang bản vẽ khác không mất khung cắt (08/12)
                db.Run(tr => SyncDoorTags(tr, db, settings, _ => true)); // ký hiệu cửa (V8b): chữ theo cửa hiện tại (xref tải lại…), giữ chữ gõ tay
                db.Run(tr => SyncDoorBoards(tr, db, settings, project)); // bảng thống kê cửa: chỉ mục đổi, giữ sửa tay (spec project/door-board.md B3)
                if (clips > 0)
                {
                    ProjectRuntime.Logger?.Info($"⟳: nâng {clips} khung cắt (XCLIP) sang liên kết chặt.");
                }

                ed.WriteMessage($"\nTP-Arch: đã cập nhật {plans} khung nhìn (mặt bằng / trích đoạn), {marks} ký hiệu cos theo khung công trình.");
                TPArch.UI.Feedback.Toasts.Success($"Đã cập nhật {plans} khung nhìn, {marks} cos", "refresh");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Tạo ký hiệu cos từ nét vẽ: chọn nét (có thể kèm ATTDEF tag COS / TEN) → điểm đo cos (mũi ký hiệu) → tên →
        /// lưu vào thư viện cá nhân và dùng làm ký hiệu cos của công trình; mọi cos trong bản vẽ đổi theo.
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelMarkNew)]
        public void LevelMarkNewCommand()
        {
            Run("tạo ký hiệu cos", (doc, ed, service) =>
            {
                PromptSelectionResult selection = ed.GetSelection(new PromptSelectionOptions
                {
                    MessageForAdding = "\nChọn nét vẽ ký hiệu cos (tam giác, nét, hatch; chữ cos = ATTDEF tag COS, tên tầng = tag TEN)",
                });
                if (selection.Status != PromptStatus.OK || selection.Value.Count == 0)
                {
                    return;
                }

                PromptPointResult basePoint = ed.GetPoint("\nĐiểm đo cos (mũi ký hiệu — điểm đặt khi chèn): ");
                if (basePoint.Status != PromptStatus.OK)
                {
                    return;
                }

                PromptResult name = ed.GetString(new PromptStringOptions("\nTên ký hiệu: ") { AllowSpaces = true, DefaultValue = "Cos của tôi", UseDefaultValue = true });
                if (name.Status != PromptStatus.OK)
                {
                    return;
                }

                string title = string.IsNullOrWhiteSpace(name.StringResult) ? "Cos của tôi" : name.StringResult.Trim();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                Point3d origin = basePoint.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                string block = SymbolBlocks.NewMarkBlockName(title);
                LevelMarkLibrary library = ProjectRuntime.MarkLibrary;
                SymbolBlocks.CreateDefinition(doc.Database, block, selection.Value.GetObjectIds(),
                    Matrix3d.Displacement(Point3d.Origin - origin), library.BlockFile(block));
                library.Add(new LevelMarkSymbol { Name = title, Block = block, DrawnScale = settings.DrawingScale });

                // Dùng ngay cho công trình (khung đã lưu + bản nháp trên tab nếu có).
                ProjectModel stored = service.GetCurrent();
                stored.LevelMarkerBlock = block;
                stored.LevelMarkerScale = settings.DrawingScale;
                if (service.Pending != null)
                {
                    service.Pending.LevelMarkerBlock = block;
                    service.Pending.LevelMarkerScale = settings.DrawingScale;
                }

                WriteAndRefresh(doc, ed, stored);
                ed.WriteMessage($"\nTP-Arch: đã lưu ký hiệu \"{title}\" vào thư viện cá nhân ({library.Folder}) và dùng cho công trình này.");
                service.RaiseChanged();
            });
        }

        /// <summary>Liệt kê tầng (dưới → trên) và hỏi số thứ tự. <paramref name="allowAuto"/>: 0 = tự động (trả null).</summary>
        private static BuildingLevel? ChooseLevel(Editor ed, ProjectModel project, string message, bool allowAuto = false)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(project.Levels);
            for (int i = 0; i < sorted.Count; i++)
            {
                ed.WriteMessage($"\n  {i + 1}. {sorted[i].Name}  {ProjectRules.FormatCos(sorted[i].Elevation)}");
            }

            var options = new PromptIntegerOptions($"{message} [{(allowAuto ? 0 : 1)}–{sorted.Count}]: ")
            {
                LowerLimit = allowAuto ? 0 : 1,
                UpperLimit = sorted.Count,
            };
            PromptIntegerResult result = ed.GetInteger(options);
            if (result.Status != PromptStatus.OK || result.Value == 0)
            {
                return null;
            }

            return sorted[result.Value - 1];
        }
    }
}
