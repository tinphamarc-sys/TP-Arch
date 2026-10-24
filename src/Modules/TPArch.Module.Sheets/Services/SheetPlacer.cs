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
            };
            long handle = SheetsCommands.CreateDirect(doc.Database, sheet, new Point3d(originX, originY, 0));
            _service.Refresh();
            return handle;
        }
    }
}
