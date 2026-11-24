using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Dầm tự thêm cho Triển khai phòng (24/11 — người dùng chốt "Tạo dầm thật" + "Theo trục lưới"): tầng chưa có dầm nào → dầm kiểu 200×400 (kiểu của bản vẽ cùng cỡ, không có →
    /// kiểu mặc định 200×400) trên mọi nhịp trục đi qua các phòng, đỉnh = cos sàn tầng trên, gắn lưới (đi theo lưới như dầm đặt bằng TPA_BEAM_GRID), rồi trim lại mọi dầm.
    /// Chỉ mở block tầng (đang vẽ) khi THẬT có dầm để thêm.
    /// </summary>
    internal sealed class BeamBuilderService : IBeamBuilder
    {
        public int AddGridBeams(string levelId, IReadOnlyList<IReadOnlyList<Vector2>> areas, double margin, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || areas is null || areas.Count == 0)
            {
                return 0;
            }

            try
            {
                if (BlockEditState.IsEditing())
                {
                    return BeamBuilderResults.NotNow; // nét mới sẽ lọt vào block đang REFEDIT / BEDIT (16/11)
                }

                LevelSpan current = ComponentsRuntime.CurrentLevel();
                LevelSpan? level = string.IsNullOrEmpty(levelId) ? current : ComponentsRuntime.LevelById(levelId, new Dictionary<string, LevelSpan?>(StringComparer.Ordinal));
                if (level is null)
                {
                    return 0; // tầng của phòng không còn trong khung công trình — không đoán tầng
                }

                Database db = doc.Database;
                ProjectSettings settings = ComponentsRuntime.CurrentSettings();

                // 1. Chỉ đọc: tầng đã có dầm? nhịp nào qua phòng? (ở Model — layout giấy không có lưới / dầm).
                (int Code, List<GridSpan> Spans) plan = db.Run(tr =>
                {
                    if (!GroupBlockSpaces.IsModelSpace(tr, db.CurrentSpaceId))
                    {
                        return (BeamBuilderResults.NotNow, new List<GridSpan>());
                    }

                    if (level.Id != current.Id && GroupBlockSpaces.Definitions(tr, db).Any(d => d.Data.LevelId == level.Id && !d.Data.Editing))
                    {
                        return (BeamBuilderResults.NotNow, new List<GridSpan>()); // tầng khác đang đóng block nhóm — chờ người dùng mở tầng đó
                    }

                    if (BeamReader.All(tr, db).Any(b => b.Beam.LevelId.Length == 0 || string.Equals(b.Beam.LevelId, level.Id, StringComparison.Ordinal)))
                    {
                        return (0, new List<GridSpan>()); // tầng đã có dầm (người dùng tự đặt / đã xóa bớt) — không thêm
                    }

                    List<GridSpan> spans = GridReader.All(tr, db).SelectMany(g => BeamRules.GridSpans(g.Grid)).ToList();
                    var chosen = new List<GridSpan>();
                    var axes = new List<(Vector2 Start, Vector2 End)>();
                    foreach (IReadOnlyList<Vector2> area in areas)
                    {
                        foreach (GridSpan span in BeamRules.SpansInArea(spans, area, margin))
                        {
                            if (!BeamRules.Exists(axes, span.Start, span.End))
                            {
                                chosen.Add(span);
                                axes.Add((span.Start, span.End));
                            }
                        }
                    }

                    return (0, chosen);
                });
                if (plan.Code != 0 || plan.Spans.Count == 0)
                {
                    return plan.Code;
                }

                // 2. Có dầm để thêm → tầng đang vẽ đã đóng block thì mở ra như TPA_BEAM_GRID (ADR-0022 B3), rồi tạo + trim.
                if (level.Id == current.Id)
                {
                    ComponentsRuntime.Host?.GetService<IGroupBlockEditor>()?.OpenWorkingLevel();
                }

                IReadOnlyList<BeamType> types = ComponentsRuntime.BeamTypes?.Types ?? (IReadOnlyList<BeamType>)Array.Empty<BeamType>();
                bool Is200x400(BeamType t) => Math.Abs(t.Width - 200) < 0.5 && Math.Abs(t.Depth - 400) < 0.5;
                BeamType type = types.FirstOrDefault(Is200x400) ?? BeamRules.Defaults().First(Is200x400);
                return db.Run(tr =>
                {
                    var renderer = new BeamRenderer(tr, db, settings);
                    foreach (GridSpan span in plan.Spans)
                    {
                        Beam beam = BeamRules.Create(type, span.Start, span.End, 0, span.Name, span.Bulge);
                        BeamRules.Attach(beam, span);
                        BeamRules.ApplyLevel(beam, level.Id, level.Top);
                        renderer.Create(beam);
                    }

                    renderer.RetrimAll();
                    ComponentScheduleRenderer.UpdateAll(tr, db, settings);
                    return plan.Spans.Count;
                });
            }
            catch (System.Exception ex)
            {
                // Dịch vụ phụ của lệnh khác (⟳, triển khai phòng): lỗi chỉ báo, không làm hỏng lệnh gọi.
                ComponentsRuntime.Logger?.Error("Không thêm được dầm tự động cho phòng.", ex);
                error = ex.Message;
                return -1;
            }
        }
    }
}
