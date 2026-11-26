using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Abstractions;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Commands;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>Tạo khung bản vẽ cho module khác (R5a — kịch bản bản vẽ đặt sẵn vào khung). Đăng ký <see cref="ISheetPlacer"/>.</summary>
    internal sealed class SheetPlacer : ISheetPlacer
    {
        private readonly SheetService _service;

        public SheetPlacer(SheetService service)
        {
            _service = service;
        }

        public long CreateSheet(string name, string group, string paper, bool landscape, double scale, double originX, double originY)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return 0;
            }

            var sheet = new SheetFrame
            {
                Name = name ?? string.Empty,
                Group = string.IsNullOrWhiteSpace(group) ? SheetRules.Groups[0].Name : group,
                Paper = paper,
                Landscape = landscape,
                Scale = scale > 0 ? scale : 100,
                Placed = true, // chỗ module đặt — người dùng dời khung sau đó thì tool giữ độ lệch (24/11)
                PlacedX = originX,
                PlacedY = originY,
            };
            long handle = SheetsCommands.CreateDirect(doc.Database, sheet, new Point3d(originX, originY, 0));
            _service.Refresh();
            return handle;
        }

        public bool UpdateSheet(long handle, string paper, bool landscape, double scale, double originX, double originY)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || handle == 0)
            {
                return false;
            }

            SheetUpdateResult result = SheetsCommands.UpdateDirect(doc.Database, handle, paper, landscape, scale, new Point3d(originX, originY, 0), out List<string>? adopted);
            if (adopted != null)
            {
                doc.Editor.WriteMessage("\nTP-Arch: khung bản vẽ — " + SheetsCommands.AdoptedEditsMessage + (adopted.Count > 0 ? " (" + string.Join("; ", adopted) + ")" : string.Empty) + ".");
                TPArch.UI.Feedback.Toasts.Warning("Đã nhận chữ sửa tay trên khung tên", "sheet.sync");
            }

            if (result == SheetUpdateResult.PartnerEdits)
            {
                doc.Editor.WriteMessage("\nTP-Arch: chưa dời khung bản vẽ theo hình — " + SheetsCommands.PartnerEditsMessage + ".");
                TPArch.UI.Feedback.Toasts.Warning("Khung bản vẽ có sửa chưa đồng bộ", "sheet.sync");
            }

            if (result == SheetUpdateResult.Changed)
            {
                _service.Refresh();
            }

            return result == SheetUpdateResult.Changed;
        }
    }
}
