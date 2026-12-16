using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_PERF (chỉ gõ — 16/12, AGENTS.md mục 33 "đo trước khi báo xong"): đo trên bản vẽ đang mở các bước đọc chạy sau MỖI lệnh / mỗi lần bấm của bộ triển khai phòng:
    /// tìm bộ (quét cả Model ↔ qua định nghĩa block neo), xét bộ cần vẽ lại (đọc mô hình cho từng bộ ↔ một lần cho mọi bộ), kèm thời gian từng bước. Chỉ đọc
    /// (<c>doc.ReadOnly</c> — không bước UNDO), in ra dòng lệnh + ghi log để người dùng gửi kèm khi thấy chậm.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.Perf, CommandFlags.NoHistory | CommandFlags.NoUndoMarker)]
        public void PerfCommand()
        {
            Run("đo tốc độ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                string report = doc.ReadOnly(tr =>
                {
                    var text = new StringBuilder();
                    var watch = Stopwatch.StartNew();
                    List<(ObjectId Id, RoomDeploy Deploy)> scanned = ViewReader.All(tr, db).RoomDeploys;
                    long scanMs = watch.ElapsedMilliseconds;
                    watch.Restart();
                    List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.RoomDeploys(tr, db);
                    long fastMs = watch.ElapsedMilliseconds;
                    bool same = scanned.Select(d => d.Id).SequenceEqual(deploys.Select(d => d.Id));
                    text.Append(string.Format(CultureInfo.InvariantCulture, "tìm bộ: quét Model {0} ms, qua block neo {1} ms ({2} bộ{3})",
                        scanMs, fastMs, deploys.Count, same ? string.Empty : $" — KHÁC: quét được {scanned.Count}"));
                    if (!same)
                    {
                        ProjectRuntime.Logger?.Warn("TPA_PERF: tìm bộ qua block neo khác quét Model — " + string.Join(",", scanned.Select(d => d.Id.Handle.ToString()))
                            + " ↔ " + string.Join(",", deploys.Select(d => d.Id.Handle.ToString())));
                    }

                    if (deploys.Count == 0)
                    {
                        return text.ToString();
                    }

                    // Xét bộ cần vẽ lại = việc của bộ theo dõi sau lệnh và đầu lệnh đồng bộ. Lần 1 đọc mô hình cho từng bộ (cách cũ), lần 2 một lần cho mọi bộ.
                    foreach (bool cached in new[] { false, true })
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project) { Stats = new PerfStats() };
                        if (cached)
                        {
                            renderer.CacheModel();
                        }

                        watch.Restart();
                        int dirty = 0;
                        foreach ((ObjectId id, RoomDeploy deploy) in deploys)
                        {
                            if (tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && renderer.CheckDeploy(reference, deploy, modelUnchanged: false) != DeployDirt.None)
                            {
                                dirty++;
                            }
                        }

                        text.Append(string.Format(CultureInfo.InvariantCulture, "\nxét {0} bộ ({1}): {2} ms, cần vẽ lại {3} — {4}",
                            deploys.Count, cached ? "đọc mô hình một lần" : "đọc mô hình từng bộ", watch.ElapsedMilliseconds, dirty, renderer.Stats));
                    }

                    return text.ToString();
                });
                ed.WriteMessage("\nTP-Arch đo tốc độ — " + report.Replace("\n", "\n  "));
                ProjectRuntime.Logger?.Info("TPA_PERF: " + report.Replace("\n", " | "));
            });
        }
    }
}
