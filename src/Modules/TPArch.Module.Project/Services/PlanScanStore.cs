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

        /// <summary>
        /// Đường cắt vừa dời hay chép: mặt bằng nào đi cùng thì khung quét của nó đi theo (mọi mặt cắt dùng nó thấy chỗ mới), mặt bằng nào được chép thì có khung riêng cho mặt cắt chép
        /// (<see cref="PlanScans.Follow"/>). Trả true = có khung đổi.
        /// </summary>
        /// <param name="sections">Mặt cắt + phép dời của đường cắt nó bám; danh sách mặt bằng của nó được sửa tại chỗ.</param>
        public static bool Follow(Transaction tr, Database db, ProjectModel project, TPArch.Core.Settings.ProjectSettings settings,
            IEnumerable<(SectionView View, Func<Vector2, Vector2> Map)> sections, IReadOnlyCollection<(Vector2 At, bool Touched)> parts)
        {
            PlanScanSet set;
            try
            {
                set = EnvelopeStore.ReadNamed(tr, db, PlanScans.NodKey) is DataEnvelope envelope ? PlanScans.Serializer.Unwrap(envelope) : new PlanScanSet();
            }
            catch (System.Exception)
            {
                return false; // ghi bằng bản mới hơn: không đọc được thì không ghi đè
            }

            List<PlanScan> all = All(tr, db, project, settings);
            var went = new HashSet<string>(StringComparer.Ordinal);
            var copies = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach ((SectionView view, Func<Vector2, Vector2> map) in sections)
            {
                for (int i = 0; i < view.PlanIds.Count; i++)
                {
                    string id = view.PlanIds[i];
                    if (went.Contains(id) || !(all.FirstOrDefault(s => s.Id == id) is PlanScan plan))
                    {
                        continue;
                    }

                    Vector2 origin = map(plan.Origin);
                    string key = FormattableString.Invariant($"{id}/{Math.Round(origin.X)}/{Math.Round(origin.Y)}");
                    if (copies.TryGetValue(key, out string? known))
                    {
                        view.PlanIds[i] = known; // hai mặt cắt chép cùng một mặt bằng: chung một khung
                    }
                    else if (PlanScans.Follow(plan, map, parts, out bool copied) is PlanScan next)
                    {
                        int at = set.Items.FindIndex(s => s.Id == id);
                        if (copied)
                        {
                            set.Items.Add(next);
                            copies[key] = view.PlanIds[i] = next.Id;
                        }
                        else if (at >= 0)
                        {
                            set.Items[at] = next;
                            went.Add(id);
                        }
                    }
                }
            }

            if (went.Count + copies.Count == 0)
            {
                return false;
            }

            Write(tr, db, set);
            return true;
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

        /// <summary>Mã + tên các mặt bằng như <see cref="All"/>, dưới lên trên, cho bảng nhỏ: hỏi mỗi lần bấm chọn nên không quét cả bản vẽ.</summary>
        public static List<(string Id, string Name)> Names(Transaction tr, Database db, ProjectModel project)
        {
            List<PlanScan> scans = Read(tr, db).Items;
            foreach (PlanView view in ViewReader.PlanTitles(tr, db).Where(v => v.GridHandle != 0 && scans.All(s => s.Id != LegacyPrefix + v.Id)).ToList())
            {
                scans.Add(new PlanScan { Id = LegacyPrefix + view.Id, LevelId = view.LevelId ?? string.Empty, Name = "Mặt bằng" });
            }

            return PlanScans.Ordered(scans, project.Levels).Select(s => (s.Id, PlanScans.NameOf(s, project.Levels))).ToList();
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
