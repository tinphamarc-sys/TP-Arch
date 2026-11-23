using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;

namespace TPArch.Module.Sheets.Commands
{
    /// <summary>
    /// TPA_SHEET_SYNC — đưa dữ liệu khung bản vẽ theo khung tên người dùng sửa bằng lệnh AutoCAD (ADR-0011 I7): gõ tay = cả Model;
    /// TPA_SHEET_SYNC_AUTO = bộ theo dõi gửi, chỉ khung vừa sửa trong phiên.
    /// </summary>
    public sealed partial class SheetsCommands
    {
        [CommandMethod(SheetsCommandNames.Sync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncSheets() => RunSheetSync(null);

        [CommandMethod(SheetsCommandNames.SyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncSheetsAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, SheetsCommandNames.SyncAuto);
            if (scope != null)
            {
                RunSheetSync(scope);
            }
        }

        private static void RunSheetSync(HashSet<long>? scope)
        {
            Run("đồng bộ khung tên", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var messages = new List<string>();
                var scaled = new List<(long Handle, string Id, string Paper, bool Landscape, double Scale)>();
                db.Run(tr =>
                {
                    (Dictionary<string, List<FieldChange>> edits, HashSet<long> handles) = SheetEditSync.Collect(tr, db, scope);
                    scaled.AddRange(SheetEditSync.ScaleEdits(tr, db, scope)); // đọc TRƯỚC khi vẽ lại (vẽ lại đặt Scale về tỷ lệ cũ)
                    if (handles.Count == 0 && scaled.Count == 0)
                    {
                        return;
                    }

                    handles.UnionWith(scaled.Select(x => x.Handle));
                    Rewrite(tr, db, frames =>
                    {
                        foreach (SheetFrame frame in frames)
                        {
                            if (scaled.FirstOrDefault(x => x.Id == frame.Id) is var hit && hit.Id != null)
                            {
                                frame.Scale = hit.Scale; // vẽ lại khung ĐÚNG cỡ + chỗ người dùng thấy (SCALE quanh góc khác cũng đúng), rồi hình bên trong theo ở dưới
                            }
                        }

                        messages.AddRange(SheetEditSync.Apply(frames, edits));
                        return SheetRules.Renumber(frames) + 1; // bản sao → đánh số lại
                    }, handles);
                });

                // Scale X sửa tay = đổi tỷ lệ khung (23/11): đi đúng đường của bảng nhỏ — module sở hữu hình (mặt bằng / bộ triển khai…) vẽ lại hình, không thì đổi riêng khung.
                var failed = new List<string>();
                foreach ((long handle, string _, string paper, bool landscape, double scale) in scaled)
                {
                    string text = "1:" + scale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                    try
                    {
                        SheetContentResult? owned = SheetsRuntime.Host?.GetService<ISheetContent>()?.Apply(handle, paper, landscape, scale, false);
                        messages.Add(owned?.Message ?? $"khung bản vẽ → tỷ lệ {text} (theo Scale X)");
                        if (owned?.Warning == true)
                        {
                            failed.Add(owned.Message);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        SheetsRuntime.Logger?.Error("Đổi tỷ lệ khung theo Scale X.", ex);
                        failed.Add($"khung → {text}: hình bên trong chưa vẽ lại được");
                    }
                }

                if (failed.Count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Khung bản vẽ: " + failed[0], "sheet.sync");
                }

                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }

                service.Refresh();
            });
        }
    }
}
