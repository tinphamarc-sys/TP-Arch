using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Core.Settings;

[assembly: CommandClass(typeof(TPArch.Robot.Probe.Redraws))]

namespace TPArch.Robot.Probe
{
    /// <summary>
    /// Bắt tool vẽ lại đúng như lúc một thay đổi KHÁC làm nó vẽ lại (đổi lưới chung, đổi tỷ lệ…): thứ người dùng đã sửa tay phải còn nguyên (AGENTS mục 29). Bước <c>tudo</c> gửi lệnh này
    /// sau mỗi lệnh sửa.
    /// </summary>
    public sealed class Redraws
    {
        internal static ITpaHost? Host { get; set; }

        [CommandMethod("TPA_THU_VE_LUOI")]
        public void Grids()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            ProjectSettings settings = Host?.GetService<ISettingsService>()?.GetCurrent() ?? new ProjectSettings();
            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach ((ObjectId id, PlacedGrid grid) in GridReader.InModel(tr, doc.Database).ToList())
                {
                    new GridRenderer(tr, doc.Database, settings).Update((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), grid);
                }

                tr.Commit();
            }
        }
    }
}
