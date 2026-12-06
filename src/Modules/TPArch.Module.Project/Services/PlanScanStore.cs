using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mặt bằng đã quét của bản vẽ (V6-7, NOD <see cref="PlanScans.NodKey"/>) + khung mặt bằng tầng cũ (<c>tpa.planview</c>) tự coi là mặt bằng đã quét (gốc = gốc lưới, khung = lưới +
    /// bóng) — bản vẽ cũ không phải quét lại. Chỉ đọc / ghi dữ liệu, không vẽ.
    /// </summary>
    internal static class PlanScanStore
    {
        /// <summary>Tiền tố mã mặt bằng suy từ khung mặt bằng tầng cũ.</summary>
        public const string LegacyPrefix = "pv:";

        public static PlanScanSet Read(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, PlanScans.NodKey);
            if (envelope != null)
            {
                try
                {
                    return PlanScans.Serializer.Unwrap(envelope);
                }
                catch (System.Exception)
                {
                    // Bản mới hơn / hỏng: coi như chưa quét (quét lại được, không mất gì khác).
                }
            }

            return new PlanScanSet();
        }

        public static void Write(Transaction tr, Database db, PlanScanSet set) =>
            EnvelopeStore.WriteNamed(tr, db, PlanScans.NodKey, PlanScans.Serializer.Wrap(set ?? new PlanScanSet()));

        /// <summary>Thêm một mặt bằng đã quét (ghi ngay). Dữ liệu cũ có mà không đọc được (bản mới hơn / hỏng) → báo lỗi, KHÔNG ghi đè.</summary>
        public static void Add(Transaction tr, Database db, PlanScan scan)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, PlanScans.NodKey);
            PlanScanSet set;
            try
            {
                set = envelope is null ? new PlanScanSet() : PlanScans.Serializer.Unwrap(envelope);
            }
            catch (System.Exception ex)
            {
                throw new InvalidOperationException("Dữ liệu mặt bằng đã quét của bản vẽ không đọc được (bản TP-Arch mới hơn?) — không ghi đè. Cập nhật TP-Arch rồi thử lại.", ex);
            }

            set.Items.Add(scan);
            Write(tr, db, set);
        }

        /// <summary>Mặt bằng đã quét + khung mặt bằng tầng cũ chưa có bản quét cùng tầng.</summary>
        public static List<PlanScan> All(Transaction tr, Database db, ProjectModel project, TPArch.Core.Settings.ProjectSettings settings)
        {
            List<PlanScan> scans = Read(tr, db).Items;
            var result = new List<PlanScan>(scans);
            foreach (PlanScan legacy in Legacy(tr, db, project, settings))
            {
                if (!result.Any(s => s.Id == legacy.Id))
                {
                    result.Add(legacy);
                }
            }

            return result;
        }

        /// <summary>Tìm theo mã (kể cả mặt bằng suy từ khung tầng cũ).</summary>
        public static List<PlanScan> Find(Transaction tr, Database db, ProjectModel project, TPArch.Core.Settings.ProjectSettings settings, IEnumerable<string> ids)
        {
            List<PlanScan> all = All(tr, db, project, settings);
            return (ids ?? Enumerable.Empty<string>()).Select(id => all.FirstOrDefault(s => s.Id == id)).Where(s => s != null).Select(s => s!).ToList();
        }

        /// <summary>Khung mặt bằng tầng cũ → mặt bằng đã quét (khung = lưới + bóng tên, gốc = gốc lưới).</summary>
        private static IEnumerable<PlanScan> Legacy(Transaction tr, Database db, ProjectModel project, TPArch.Core.Settings.ProjectSettings settings)
        {
            ViewSet views = ViewReader.All(tr, db);
            foreach ((ObjectId _, PlanView view) in views.Plans)
            {
                if (view.GridHandle == 0 || !db.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) || gridId.IsErased
                    || !(GridReader.TryRead(tr, tr.GetObject(gridId, OpenMode.ForRead)) is PlacedGrid grid))
                {
                    continue;
                }

                (Vector2 lo, Vector2 hi) = ViewRules.GridBounds(grid.System, GridRenderer.BubbleRadius(settings, grid));
                var corners = new[] { lo, new Vector2(hi.X, lo.Y), hi, new Vector2(lo.X, hi.Y) }
                    .Select(p => ViewRendererMath.ToWorld(p, grid.Origin, grid.Angle)).ToList();
                BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == view.LevelId);
                yield return new PlanScan
                {
                    Id = LegacyPrefix + view.Id,
                    LevelId = view.LevelId ?? string.Empty,
                    Cos = level?.Elevation ?? 0,
                    Name = level?.Name ?? "Mặt bằng",
                    MinX = corners.Min(p => p.X),
                    MinY = corners.Min(p => p.Y),
                    MaxX = corners.Max(p => p.X),
                    MaxY = corners.Max(p => p.Y),
                    OriginX = grid.Origin.X,
                    OriginY = grid.Origin.Y,
                };
            }
        }
    }
}
